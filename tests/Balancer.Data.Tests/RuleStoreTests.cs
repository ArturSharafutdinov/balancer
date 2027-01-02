using Balancer.Core.Rules;
using Microsoft.Data.Sqlite;

namespace Balancer.Data.Tests;

public sealed class RuleStoreTests : IDisposable
{
    private static readonly DateTimeOffset s_now = new(2027, 1, 14, 20, 0, 0, TimeSpan.FromHours(3));
    private static readonly RuleSet s_rules = new()
    {
        Schedule = [new ScheduleInterval(DayOfWeek.Friday, new TimeSpan(18, 30, 0), TimeSpan.FromHours(6.5))],
        DailyLimit = TimeSpan.FromHours(3),
        WeeklyLimit = null,
        Warning = TimeSpan.FromMinutes(15),
        Extensions = new ExtensionRules(2, ExtensionPeriod.Day, TimeSpan.FromMinutes(20)),
        Programs = [@"C:\Games\Игра.exe"],
        DayStart = TimeSpan.FromHours(5),
        StartsWithWindows = false,
    };

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "balancer-tests-" + Guid.NewGuid().ToString("N"));
    private readonly SqliteConnection _connection;
    private readonly RuleStore _store;

    public RuleStoreTests()
    {
        _connection = Database.OpenForWriting(Path.Combine(_folder, "balancer.db"));
        _store = new RuleStore(_connection);
    }

    public void Dispose()
    {
        _connection.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void A_new_database_has_no_rules()
    {
        RuleBook book = _store.Load();

        Assert.Null(book.Current);
        Assert.Empty(book.Pending);
    }

    [Fact]
    public void Rules_and_waiting_changes_are_read_back()
    {
        RuleBook book = RuleBook.Empty.Save(new RuleSet(), s_rules, s_now);
        book = book.Save(s_rules, s_rules with { Schedule = null }, s_now);
        _store.Save(book, s_now);

        RuleBook loaded = _store.Load();

        Assert.True(RulesComparison.AreSame(s_rules, loaded.Current!));
        RuleChange change = Assert.Single(loaded.Pending);
        Assert.Equal(book.Pending[0].Id, change.Id);
        Assert.Equal(s_now.AddHours(24), change.EffectiveAt);
        Assert.True(RulesComparison.AreSame(s_rules, change.Before));
        Assert.Null(change.After.Schedule);
    }

    [Fact]
    public void Every_version_of_the_rules_is_kept_once()
    {
        _store.Save(new RuleBook(s_rules, []), s_now);
        _store.Save(new RuleBook(s_rules with { }, []), s_now.AddHours(1));
        _store.Save(new RuleBook(s_rules with { DailyLimit = TimeSpan.FromHours(1) }, []), s_now.AddHours(2));

        Assert.Equal(2, Count("rule_sets"));
        Assert.Equal(TimeSpan.FromHours(1), _store.Load().Current!.DailyLimit);
    }

    [Fact]
    public void Time_of_the_first_rules_is_remembered()
    {
        Assert.Null(_store.Load().FirstSavedAt);
        _store.Save(new RuleBook(s_rules, []), s_now);
        _store.Save(new RuleBook(s_rules with { DailyLimit = TimeSpan.FromHours(1) }, []), s_now.AddHours(30));

        Assert.Equal(s_now, _store.Load().FirstSavedAt);
    }

    [Fact]
    public void Rules_that_were_set_up_once_are_remembered()
    {
        RuleSet schedule = new() { Schedule = [] };
        _store.Save(new RuleBook(schedule, []), s_now);
        Assert.Equal(RuleGroups.None, _store.Load().SetUp);

        _store.Save(new RuleBook(schedule with { Warning = TimeSpan.FromMinutes(5) }, []), s_now);
        _store.Save(new RuleBook(schedule, []), s_now);
        Assert.Equal(RuleGroups.Limits, _store.Load().SetUp);
        Assert.True(RulesComparison.AreSame(schedule, _store.Load().Current!));

        _store.Save(new RuleBook(schedule with { StartsWithWindows = false }, []), s_now);
        _store.Save(new RuleBook(schedule, []), s_now);
        Assert.Equal(RuleGroups.All, _store.Load().SetUp);
        Assert.True(RulesComparison.AreSame(schedule, _store.Load().Current!));
    }

    [Fact]
    public void Cancelled_changes_disappear()
    {
        RuleBook book = new RuleBook(s_rules, []).Save(s_rules, s_rules with { DailyLimit = null }, s_now);
        _store.Save(book, s_now);
        _store.Save(book.Cancel(book.Pending[0].Id), s_now);

        Assert.Empty(_store.Load().Pending);
    }

    [Fact]
    public void Extensions_are_found_by_the_time_they_were_used()
    {
        Extension early = new(s_now, s_now.AddMinutes(30)), late = new(s_now.AddHours(1), s_now.AddHours(2));
        _store.AddExtension(early);
        _store.AddExtension(late);

        Assert.Equal([early, late], _store.FindExtensions(s_now));
        Assert.Equal([late], _store.FindExtensions(s_now.AddMinutes(1)));
    }

    [Fact]
    public void Attempts_are_recorded()
    {
        _store.AddAttempt(s_now, "Hades II", BlockCause.DailyLimit);

        Assert.Equal(1, Count("block_events WHERE program = 'Hades II' AND cause = 'DailyLimit' AND utc_offset_minutes = 180"));
    }

    private long Count(string source)
    {
        using SqliteCommand command = _connection.CreateCommand();
#pragma warning disable CA2100 // Constants from this file.
        command.CommandText = "SELECT count(*) FROM " + source;
#pragma warning restore CA2100
        return (long)command.ExecuteScalar()!;
    }
}
