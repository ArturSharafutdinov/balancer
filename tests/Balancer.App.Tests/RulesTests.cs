using System.IO;
using Balancer.App.Localization;
using Balancer.App.Rules;
using Balancer.Core.Commands;
using Balancer.Core.Rules;

namespace Balancer.App.Tests;

public sealed class RulesTests : IDisposable
{
    private const string Minecraft = @"C:\Games\Minecraft\Minecraft.exe", Epic = @"C:\Epic Games\Launcher.exe";
    private static readonly RuleSet s_rules = new()
    {
        Schedule = [new ScheduleInterval(DayOfWeek.Friday, TimeSpan.FromHours(18.5), TimeSpan.FromHours(3))],
        DailyLimit = TimeSpan.FromHours(3),
        WeeklyLimit = TimeSpan.FromHours(12),
        Programs = [Minecraft],
    };

    public void Dispose() => Localizer.Current.Language = Language.English;

    [Fact]
    public async Task StricterRule_AppliesAtOnce()
    {
        using FakeAgent agent = new(s_rules);
        RulesViewModel page = Open(agent);
        Assert.Empty(page.Lines);

        page.DailyLimit.Less.Execute(null);
        AssertLine(page, "Daily limit: 3 h → 2 h 45 min", "Starts right after saving", "Undo", canSave: true);
        Assert.Empty(agent.Requests);

        await page.SaveAsync();

        AssertLine(page, "Saved", "New rules are in effect", null);
        Assert.Equal(TimeSpan.FromMinutes(165), agent.Book.Current!.DailyLimit);
        Assert.NotNull(agent.Book.Current.Schedule);
        AgentRequest request = agent.Requests.Single();
        Assert.Equal((AgentCommand.Save, s_rules.DailyLimit, TimeSpan.FromMinutes(165)), (request.Command, request.Before!.DailyLimit, request.After!.DailyLimit));
    }

    [Theory]
    [InlineData("en", "Daily limit: 3 h → 3 h 15 min", "Starts 24 hours after saving", "Starts tomorrow at 20:20", "Old rules apply until then", "Cancel change")]
    [InlineData("ru", "Дневной лимит: 3 ч → 3 ч 15 мин", "Применится через 24 часа", "Применится завтра в 20:20", "До этого действуют старые правила", "Отменить изменение")]
    public async Task LooserRule_WaitsAndCanBeCancelled(string language, string change, string delay, string starts, string old, string cancel)
    {
        Localizer.Current.Language = Language.All.Single(l => l.Code == language);
        using FakeAgent agent = new(s_rules);
        RulesViewModel page = Open(agent);

        page.DailyLimit.More.Execute(null);
        Assert.Equal((change, delay), (page.Lines.Single().Title, page.Lines.Single().Note));
        await page.SaveAsync();

        AssertLine(page, starts, old, cancel);
        Assert.Equal(change, page.Lines.Single().Details);
        Assert.Equal(TimeSpan.FromHours(3), agent.Book.Current!.DailyLimit);
        Assert.Equal(TimeSpan.FromMinutes(195), agent.Book.Pending.Single().After.DailyLimit);

        Guid id = page.Lines.Single().Change!.Value;
        await page.CancelAsync(id);

        Assert.Empty(page.Lines);
        Assert.Empty(agent.Book.Pending);
        Assert.Equal(Localizer.Current.Duration(TimeSpan.FromHours(3)), page.DailyLimit.Text);
        Assert.Equal((AgentCommand.Cancel, id), (agent.Requests[^1].Command, agent.Requests[^1].Change));
    }

    [Fact]
    public async Task WaitingChange_TakesEffectWhileWindowIsOpen()
    {
        using FakeAgent agent = new(s_rules);
        RulesViewModel page = Open(agent);
        page.DailyLimit.More.Execute(null);
        await page.SaveAsync();

        agent.Wait(TimeSpan.FromHours(4));
        agent.Rules.Load();
        Assert.Equal("Starts today at 20:20", page.Lines.Single().Title);

        agent.Wait(TimeSpan.FromHours(20));
        agent.Rules.Load();
        Assert.Empty(page.Lines);
        Assert.Equal("3 h 15 min", page.DailyLimit.Text);
    }

    [Fact]
    public async Task SeveralWaitingChanges_AreNamedAndCancelledSeparately()
    {
        using FakeAgent agent = new(s_rules);
        RulesViewModel page = Open(agent);
        page.DailyLimit.More.Execute(null);
        await page.SaveAsync();
        page.WeeklyLimit.More.Execute(null);
        await page.SaveAsync();

        Assert.Equal(["Daily limit: 3 h → 3 h 15 min", "Weekly limit: 12 h → 12 h 30 min"], page.Lines.Select(line => line.Title));
        Assert.All(page.Lines, line => Assert.Equal("Starts tomorrow at 20:20", line.Note));

        await page.CancelAsync(page.Lines[1].Change!.Value);

        Assert.Equal(("3 h 15 min", "12 h"), (page.DailyLimit.Text, page.WeeklyLimit.Text));
        Assert.Equal("Starts tomorrow at 20:20", page.Lines.Single().Title);
    }

    [Fact]
    public async Task OldValue_ReplacesWaitingChangeAtOnce()
    {
        using FakeAgent agent = new(s_rules);
        RulesViewModel page = Open(agent);
        page.DailyLimit.More.Execute(null);
        await page.SaveAsync();

        page.DailyLimit.Less.Execute(null);
        Assert.Equal("Starts right after saving", page.Lines.Single().Note);
        await page.SaveAsync();

        AssertLine(page, "Saved", "New rules are in effect", null);
        Assert.Empty(agent.Book.Pending);
    }

    [Fact]
    public async Task FirstRules_ApplyAtOnce()
    {
        using FakeAgent agent = new();
        RulesViewModel page = Open(agent);
        Assert.Equal(("No limit", "No limit"), (page.DailyLimit.Text, page.WeeklyLimit.Text));
        Assert.False(page.DailyLimit.More.CanExecute(null));

        page.HasDailyLimit = true;
        page.ExtensionCount.More.Execute(null);
        Assert.Equal(("2 changes", "Start right after saving"), (page.Lines.Single().Title, page.Lines.Single().Note));
        Assert.Equal($"Daily limit: no limit → 3 h{Environment.NewLine}Extensions: 2 per week, 30 min", page.Lines.Single().Details);
        await page.SaveAsync();

        Assert.Equal("Saved", page.Lines.Single().Title);
        Assert.Equal((TimeSpan.FromHours(3), 2), (agent.Book.Current!.DailyLimit, agent.Book.Current.Extensions.Count));
        Assert.Null(agent.Book.Current.Schedule);
    }

    [Fact]
    public async Task FirstRulesAfterSchedule_ApplyAtOnceAndOnlyOnce()
    {
        using FakeAgent agent = new(new RuleSet { Schedule = s_rules.Schedule });
        RulesViewModel page = Open(agent);

        page.ExtensionCount.More.Execute(null);
        Assert.Equal("Starts right after saving", page.Lines.Single().Note);
        await page.SaveAsync();
        Assert.Equal(2, agent.Book.Current!.Extensions.Count);

        page.ExtensionCount.More.Execute(null);
        Assert.Equal("Starts 24 hours after saving", page.Lines.Single().Note);
    }

    [Fact]
    public async Task FirstRulesLongAfterSchedule_Wait()
    {
        using FakeAgent agent = new(new RuleSet { Schedule = s_rules.Schedule });
        RulesViewModel page = Open(agent);
        agent.Wait(TimeSpan.FromDays(30));

        page.ExtensionCount.More.Execute(null);
        Assert.Equal("Starts 24 hours after saving", page.Lines.Single().Note);
        await page.SaveAsync();

        Assert.Equal(1, agent.Book.Current!.Extensions.Count);
        Assert.Single(agent.Book.Pending);
    }

    [Theory]
    [InlineData("en", "Windows programs can't be blocked", "Balancer can't block itself", "Steam is already listed")]
    [InlineData("ru", "Программы Windows блокировать нельзя", "Balancer не может заблокировать себя", "Steam уже есть в списке")]
    public void ProgramThatCannotBeBlocked_IsExplainedAndNotAdded(string language, string windows, string balancer, string steam)
    {
        Localizer.Current.Language = Language.All.Single(l => l.Code == language);
        using FakeAgent agent = new(s_rules);
        string? picked = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        RulesViewModel page = new(agent.Rules, () => picked);
        agent.Rules.Load();
        Assert.Empty(page.ProgramNote);

        page.AddProgram.Execute(null);
        Assert.Equal(windows, page.ProgramNote);
        picked = @"C:\Apps\Balancer\Balancer.exe";
        page.AddProgram.Execute(null);
        Assert.Equal(balancer, page.ProgramNote);
        picked = @"C:\Steam\steam.exe";
        page.AddProgram.Execute(null);
        // The window reads the rules again when the dialog closes, and the explanation has to stay.
        agent.Rules.Load();
        Assert.Equal(steam, page.ProgramNote);
        Assert.False(page.HasChanges);

        picked = Epic;
        page.AddProgram.Execute(null);
        Assert.Empty(page.ProgramNote);
        Assert.Equal(3, page.Programs.Count);
    }

    [Fact]
    public void Limits_TurnOffSeparatelyAndReturnToSameValue()
    {
        using FakeAgent agent = new(s_rules with { DailyLimit = TimeSpan.FromHours(2) });
        RulesViewModel page = Open(agent);

        page.HasDailyLimit = false;
        Assert.Equal(("No limit", "12 h"), (page.DailyLimit.Text, page.WeeklyLimit.Text));
        Assert.Equal(("Daily limit: 2 h → no limit", "Starts 24 hours after saving"), (page.Lines.Single().Title, page.Lines.Single().Note));

        page.HasDailyLimit = true;
        Assert.Equal("2 h", page.DailyLimit.Text);
        Assert.Empty(page.Lines);
    }

    [Fact]
    public async Task AgentThatDoesNotAnswer_LeavesInput()
    {
        using FakeAgent agent = new(s_rules, isRunning: false);
        RulesViewModel page = Open(agent);
        page.DailyLimit.Less.Execute(null);

        await page.SaveAsync();

        AssertLine(page, "Not saved", "Background agent isn't answering. Try again.", "Undo", canSave: true);
        Assert.Equal("2 h 45 min", page.DailyLimit.Text);
        Assert.Equal(TimeSpan.FromHours(3), agent.Book.Current!.DailyLimit);

        page.DailyLimit.Less.Execute(null);
        Assert.Equal("Daily limit: 3 h → 2 h 30 min", page.Lines.Single().Title);
    }

    [Fact]
    public async Task AgentThatRefuses_LeavesInput()
    {
        using FakeAgent agent = new(s_rules) { Problem = "The daily limit must be between 0 and 24 hours." };
        RulesViewModel page = Open(agent);
        page.DailyLimit.More.Execute(null);

        await page.SaveAsync();

        AssertLine(page, "Not saved", "Background agent couldn't apply this change", "Undo", canSave: true);
        Assert.Equal("3 h 15 min", page.DailyLimit.Text);

        agent.Problem = null;
        await page.SaveAsync();
        Assert.Equal("Starts tomorrow at 20:20", page.Lines.Single().Title);
    }

    [Fact]
    public async Task LostAnswer_DoesNotHideThatRulesAreSaved()
    {
        using FakeAgent agent = new(s_rules) { LosesAnswers = true };
        RulesViewModel page = Open(agent);
        page.DailyLimit.Less.Execute(null);

        await page.SaveAsync();

        Assert.Equal("Saved", page.Lines.Single().Title);
    }

    [Fact]
    public async Task ChangeThatCouldNotBeCancelled_StaysWithButton()
    {
        using FakeAgent agent = new(s_rules);
        RulesViewModel page = Open(agent);
        page.DailyLimit.More.Execute(null);
        await page.SaveAsync();
        agent.Problem = "The disk is full.";

        await page.CancelAsync(page.Lines.Single().Change!.Value);

        AssertLine(page, "Not cancelled", "Background agent couldn't apply this change", "Cancel change");
        Assert.Single(agent.Book.Pending);
    }

    [Fact]
    public async Task EditDuringSaving_IsKept()
    {
        using FakeAgent agent = new(s_rules);
        RulesViewModel page = Open(agent);
        page.DailyLimit.Less.Execute(null);

        Task saving = page.SaveAsync();
        page.Warning.More.Execute(null);
        await saving;

        Assert.Equal("Warning: 10 min → 15 min", page.Lines.Single().Title);
        Assert.Equal((TimeSpan.FromMinutes(165), TimeSpan.FromMinutes(10)), (agent.Book.Current!.DailyLimit, agent.Book.Current.Warning));
    }

    [Fact]
    public async Task UnsavedChange_StaysWhenAnotherPageSaves()
    {
        using FakeAgent agent = new(s_rules);
        RulesViewModel page = Open(agent);
        RulesViewModel other = Open(agent);
        page.Warning.More.Execute(null);
        other.WeeklyLimit.Less.Execute(null);

        await other.SaveAsync();
        Assert.Equal("15 min", page.Warning.Text);
        await page.SaveAsync();

        Assert.Equal((TimeSpan.FromMinutes(15), TimeSpan.FromHours(11.5)), (agent.Book.Current!.Warning, agent.Book.Current.WeeklyLimit));
        Assert.Equal("11 h 30 min", page.WeeklyLimit.Text);
    }

    [Fact]
    public async Task Programs_AreAddedOnceAndRemoved()
    {
        using FakeAgent agent = new(s_rules);
        string? picked = Epic;
        RulesViewModel page = new(agent.Rules, () => picked);
        agent.Rules.Load();
        Assert.Equal(("Steam and its games", null), (page.Programs[0].Name, page.Programs[0].Path));

        page.AddProgram.Execute(null);
        page.AddProgram.Execute(null);
        picked = Minecraft.ToUpperInvariant();
        page.AddProgram.Execute(null);
        picked = null;
        page.AddProgram.Execute(null);
        Assert.Equal([("Minecraft.exe", @"C:\Games\Minecraft"), ("Launcher.exe", @"C:\Epic Games")], page.Programs.Skip(1).Select(program => (program.Name, program.Note)));
        Assert.Equal(("Launcher.exe added", "Starts right after saving"), (page.Lines.Single().Title, page.Lines.Single().Note));

        page.RemoveProgram.Execute(Minecraft);
        Assert.Equal(("2 changes", "All changes start 24 hours after saving"), (page.Lines.Single().Title, page.Lines.Single().Note));
        page.Undo();
        Assert.Equal(2, page.Programs.Count);
        Assert.Empty(page.Lines);

        page.RemoveProgram.Execute(Minecraft);
        Assert.Equal("Minecraft.exe removed", page.Lines.Single().Title);
        await page.SaveAsync();
        Assert.Empty(agent.Book.Pending.Single().After.Programs);
    }

    [Fact]
    public void Extensions_HideDetailsWhenThereAreNone()
    {
        using FakeAgent agent = new(s_rules);
        RulesViewModel page = Open(agent);

        page.IsPerDay = true;
        page.IsPerWeek = false;
        Assert.Equal("Extensions: 1 per day, 30 min", page.Lines.Single().Title);
        Assert.Equal("Starts 24 hours after saving", page.Lines.Single().Note);

        page.ExtensionLength.More.Execute(null);
        Assert.Equal("35 min", page.ExtensionLength.Text);

        page.ExtensionCount.Less.Execute(null);
        Assert.Equal("None", page.ExtensionCount.Text);
        Assert.False(page.HasExtensions);
        Assert.False(page.ExtensionCount.CanLess);
        Assert.Equal(("No extensions", "Starts right after saving"), (page.Lines.Single().Title, page.Lines.Single().Note));
    }

    [Theory]
    [InlineData(50, "45 min", "1 h")]
    [InlineData(5, "5 min", "15 min")]
    [InlineData(20 * 60, "19 h 45 min", "20 h")]
    public void Stepper_ReturnsToMultiplesOfStep(int minutes, string less, string more)
    {
        // A command can set any limit.
        using FakeAgent agent = new(s_rules with { DailyLimit = TimeSpan.FromMinutes(minutes) });
        RulesViewModel page = Open(agent);

        Click(page.DailyLimit.More);
        Assert.Equal(more, page.DailyLimit.Text);
        page.Undo();
        Click(page.DailyLimit.Less);
        Assert.Equal(less, page.DailyLimit.Text);

        static void Click(System.Windows.Input.ICommand command)
        {
            if (command.CanExecute(null))
            {
                command.Execute(null);
            }
        }
    }

    [Fact]
    public void DamagedDatabase_TurnsEditingOff()
    {
        using FakeAgent agent = new(s_rules);
        byte[] database = File.ReadAllBytes(agent.DatabasePath);
        File.WriteAllText(agent.DatabasePath, "This is not a database, but it is long enough to be checked as one by SQLite when it is opened.");
        RulesViewModel page = Open(agent);

        Assert.False(page.CanEdit);
        AssertLine(page, "Couldn't read rules", "Editing is off until rules are read", "Try again");

        File.WriteAllBytes(agent.DatabasePath, database);
        page.Lines.Single().Undo!.Execute(null);
        Assert.True(page.CanEdit);
        Assert.Equal("3 h", page.DailyLimit.Text);
    }

    private static RulesViewModel Open(FakeAgent agent)
    {
        RulesViewModel page = new(agent.Rules, () => null);
        agent.Rules.Load();
        return page;
    }

    private static void AssertLine(RulesPage page, string title, string note, string? button, bool canSave = false)
    {
        ChangeLine line = page.Lines.Single();
        Assert.Equal((title, note, button, canSave), (line.Title, line.Note, line.UndoText, line.Save is not null));
    }
}
