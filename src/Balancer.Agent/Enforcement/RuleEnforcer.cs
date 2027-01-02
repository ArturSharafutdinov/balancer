using Balancer.Agent.Tracking;
using Balancer.Core.Commands;
using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Microsoft.Data.Sqlite;

namespace Balancer.Agent.Enforcement;

/// <summary>
/// Applies the rules to running programs: warns before the end, closes games and then Steam, and carries out commands.
/// Everything happens in <see cref="Update"/>, which is called when something changes and at the time it has chosen itself.
/// </summary>
internal sealed class RuleEnforcer(
    IRuleStore store, Func<DateTimeOffset, DateTimeOffset, IReadOnlyList<Session>> findSessions, GameTracking tracking, IDesktop desktop, IAlarm alarm, Func<Moment> clock, AgentLog log)
{
    /// <summary>How long a program may take to close by itself. A game can save progress in this time.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    // Two calculations of the same deadline differ by milliseconds.
    private static readonly TimeSpan s_sameDeadline = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan s_retryDelay = TimeSpan.FromMinutes(1), s_shortestWait = TimeSpan.FromMilliseconds(50);

    private static readonly string s_windowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    private RuleBook _book = store.Load();
    private bool _isStarted;
    private int _steamProcessId;
    private bool _wasAllowed;
    private Closing? _closing;
    // What could not be closed, for example a game that runs as administrator. Trying again and again would not help.
    private (int Steam, int Programs)? _givenUp;
    private DateTimeOffset? _warnedDeadline, _cardDeadline;

    private enum Step
    {
        Games,
        Steam,
        Terminated,
    }

    private sealed record Closing(Step Step, DateTimeOffset Until, IReadOnlyList<string> Paths, string? Program, bool ShowWhenGamesAreClosed);

    /// <summary>Call it once, when everything that already runs is known.</summary>
    public void Start()
    {
        _isStarted = true;
        // A session that was taken over from the previous run of the agent is not an attempt to start a game.
        _wasAllowed = tracking.Current is not null;
        if (_book.Current is { StartsWithWindows: false })
        {
            // The installer turns autostart on again when it updates the app.
            desktop.SetAutostart(false);
        }

        Update();
    }

    public void OnSteamStarted(int processId)
    {
        _steamProcessId = processId;
        Update();
    }

    public void OnSteamStopped()
    {
        _steamProcessId = 0;
        Update();
    }

    public bool IsBlockedProgram(string path) => _book.Current?.Blocks(path) ?? false;

    /// <summary>Tells whether a game may be played now. Time of a game that is being closed at once is not recorded.</summary>
    public bool MayPlay() => _closing is null && (_book.ApplyDue(clock().Wall).Current is not { } rules || Evaluate(rules).IsAllowed);

    /// <summary>Compares what is running with the rules and does what is necessary.</summary>
    public void Update()
    {
        if (!_isStarted)
        {
            return;
        }

        try
        {
            ApplyDueChanges();
            if (_closing is null)
            {
                Check();
            }
            else
            {
                Continue(_closing);
            }
        }
        catch (SqliteException e)
        {
            log.Write($"rules were not checked: {e.Message}");
            alarm.Set(s_retryDelay);
        }
    }

    public AgentReply Execute(AgentRequest request)
    {
        switch (request)
        {
            case { Command: AgentCommand.Status }:
                return Reply();
            case { Command: AgentCommand.Extend }:
                return Extend();
            case { Command: AgentCommand.Save, Before: { } before, After: { } after }:
                if (!before.IsValid(out string? problem) || !after.IsValid(out problem))
                {
                    return Reply(problem);
                }

                if (after.Programs.Where(path => !before.Blocks(path)).Any(path => BlockedPrograms.Check(path, s_windowsFolder) is not ProgramProblem.None))
                {
                    return Reply("This program cannot be blocked.");
                }

                Replace(_book.Save(before, after, clock().Wall));
                // A program that was added just now can be the one in front.
                tracking.CheckForeground();
                Update();
                return Reply();
            case { Command: AgentCommand.Cancel, Change: { } change }:
                Replace(_book.Cancel(change));
                Update();
                return Reply();
            default:
                return Reply("The command is not complete.");
        }
    }

    /// <summary>Replaces all rules, including the changes that wait, as if the user had changed them by hand.</summary>
    public AgentReply Restore(RuleSet rules) => Execute(new AgentRequest(AgentCommand.Save, _book.Planned ?? new RuleSet(), rules));

    private bool IsPlaying => tracking.Running.Count > 0;

    private AgentReply Reply(string? problem = null)
    {
        if (_book.Current is not { } rules)
        {
            return new AgentReply(problem);
        }

        DateTimeOffset now = clock().Wall;
        DateTimeOffset? deadline = IsPlaying && _closing is null ? Evaluate(rules).Deadline : null;
        return new AgentReply(problem, deadline, RuleEngine.ExtensionsLeft(rules, now, TimeZoneInfo.Local, Extensions(rules, now).Select(e => e.UsedAt)), rules.Extensions.Length);
    }

    private AgentReply Extend()
    {
        AgentReply reply = Reply();
        DateTimeOffset now = clock().Wall;
        // Only a running session can be extended, and only from the warning.
        if (_book.Current is not { } rules || reply.Deadline is not { } deadline || deadline - rules.Warning - s_sameDeadline > now)
        {
            return reply with { Problem = "There is nothing to extend." };
        }

        if (reply.ExtensionsLeft == 0)
        {
            return reply with { Problem = "No extensions are left." };
        }

        store.AddExtension(new Extension(now, deadline + rules.Extensions.Length));
        reply = Reply();
        // The card shows the new time itself.
        _cardDeadline = reply.Deadline;
        Update();
        return reply;
    }

    private void ApplyDueChanges()
    {
        RuleBook book = _book.ApplyDue(clock().Wall);
        if (!ReferenceEquals(book, _book))
        {
            Replace(book);
        }
    }

    private void Replace(RuleBook book)
    {
        store.Save(book, clock().Wall);
        bool wasOn = _book.Current?.StartsWithWindows ?? true;
        _book = book;
        if (book.Current is { } rules && rules.StartsWithWindows != wasOn)
        {
            desktop.SetAutostart(rules.StartsWithWindows);
        }
    }

    private void Check()
    {
        DateTimeOffset now = clock().Wall;
        DateTimeOffset? next = _book.Pending.Count == 0 ? null : _book.Pending.Min(change => change.EffectiveAt);
        bool isRunning = _steamProcessId != 0 || IsPlaying;
        if (_book.Current is not { } rules || !isRunning)
        {
            // Without rules everything is allowed.
            _wasAllowed = isRunning;
            _givenUp = null;
            SetWarning(null, default, now);
            SetAlarm(next, now);
            return;
        }

        RuleState state = Evaluate(rules);
        if (!state.IsAllowed)
        {
            if (_givenUp == (_steamProcessId, tracking.Running.Count))
            {
                SetAlarm(Earliest(next, state.UnlocksAt), now);
                return;
            }

            Close(state.Cause!.Value);
            return;
        }

        _wasAllowed = true;
        _givenUp = null;
        tracking.EnsureSession();
        DateTimeOffset? deadline = IsPlaying ? state.Deadline : null;
        SetWarning(deadline, rules.Warning, now);
        if (deadline is { } end && end - rules.Warning > now)
        {
            next = Earliest(next, end - rules.Warning);
        }

        SetAlarm(Earliest(next, state.Deadline), now);
    }

    /// <summary>Shows the warning when it is time, and removes it when it does not apply any more.</summary>
    private void SetWarning(DateTimeOffset? deadline, TimeSpan warning, DateTimeOffset now)
    {
        if (!AreSame(_cardDeadline, deadline) && desktop.IsWarningOpen)
        {
            desktop.CloseWarning();
        }

        if (deadline is null)
        {
            _warnedDeadline = null;
        }
        else if (deadline - warning <= now && !AreSame(_warnedDeadline, deadline))
        {
            // After an extension the card can still be open. It already shows the right time.
            if (!AreSame(_cardDeadline, deadline) || !desktop.IsWarningOpen)
            {
                desktop.ShowWarning();
                _cardDeadline = deadline;
            }

            _warnedDeadline = deadline;
        }
    }

    private void Close(BlockCause cause)
    {
        string? game = tracking.Running.Count > 0 ? tracking.Running[0].DisplayName : null;
        bool isAttempt = !_wasAllowed;
        bool isSilent = isAttempt && game is null && desktop.StartedWithWindows(_steamProcessId);
        ClosedReason reason = isAttempt ? Enum.Parse<ClosedReason>(cause.ToString()) : ClosedReason.TimeUp;
        // The message is about Steam whenever Steam is closed too.
        string? program = _steamProcessId == 0 ? game : null;

        desktop.CloseWarning();
        _warnedDeadline = _cardDeadline = null;
        tracking.EndReason = Enum.Parse<SessionEndReason>(cause.ToString());
        if (isAttempt && !isSilent)
        {
            store.AddAttempt(clock().Wall, game ?? "Steam", cause);
            desktop.ShowClosed(reason, program);
        }

        string[] paths = [.. tracking.Running.Select(running => running.Path).OfType<string>()];
        foreach (int processId in paths.SelectMany(desktop.FindProcesses))
        {
            desktop.AskToClose(processId);
        }

        Continue(new Closing(Step.Games, clock().Wall + Patience, paths, program, ShowWhenGamesAreClosed: !isAttempt));
    }

    /// <summary>Goes through the steps of closing. Every step waits for the programs to exit, or for the end of its time.</summary>
    private void Continue(Closing closing)
    {
        DateTimeOffset now = clock().Wall;
        string[] started = [.. tracking.Running.Select(running => running.Path).OfType<string>().Except(closing.Paths)];
        if (started.Length > 0)
        {
            // Steam can still start a game while it is closing.
            closing = closing with { Step = Step.Games, Until = now + Patience, Paths = [.. closing.Paths, .. started] };
            foreach (int processId in started.SelectMany(desktop.FindProcesses))
            {
                desktop.AskToClose(processId);
            }
        }

        _closing = closing;
        if (closing.Step == Step.Games)
        {
            int[] remaining = [.. closing.Paths.SelectMany(desktop.FindProcesses)];
            if (remaining.Length > 0 && now < closing.Until)
            {
                SetAlarm(closing.Until, now);
                return;
            }

            foreach (int processId in remaining)
            {
                desktop.Terminate(processId);
            }

            // Over a game that is still closing the window would only get in the way.
            if (closing.ShowWhenGamesAreClosed)
            {
                // The window shows the time played today.
                tracking.SaveProgress();
                desktop.ShowClosed(ClosedReason.TimeUp, closing.Program);
                closing = closing with { ShowWhenGamesAreClosed = false };
            }

            if (_steamProcessId != 0)
            {
                desktop.AskSteamToExit();
            }

            _closing = closing = closing with { Step = Step.Steam, Until = now + Patience };
        }

        if ((_steamProcessId != 0 || IsPlaying) && now < closing.Until)
        {
            SetAlarm(closing.Until, now);
            return;
        }

        if (closing.Step == Step.Steam && _steamProcessId != 0)
        {
            desktop.Terminate(_steamProcessId);
            _closing = closing with { Step = Step.Terminated, Until = now + TimeSpan.FromSeconds(5) };
            SetAlarm(_closing.Until, now);
            return;
        }

        _closing = null;
        _wasAllowed = false;
        if (_steamProcessId != 0 || IsPlaying)
        {
            log.Write("a program could not be closed");
            _givenUp = (_steamProcessId, tracking.Running.Count);
        }

        Check();
    }

    private RuleState Evaluate(RuleSet rules)
    {
        Moment now = clock();
        DateTimeOffset week = RuleEngine.WeekStart(rules, now.Wall, TimeZoneInfo.Local);
        // The running session is saved only every few minutes, so its current state comes from the tracking.
        IEnumerable<PlaySegment> played = findSessions(week, now.Wall + TimeSpan.FromDays(1))
            .Where(session => session.EndReason is not null)
            .Append(tracking.CurrentAt(now)).OfType<Session>()
            .SelectMany(session => session.Segments);
        DateTimeOffset? extendedUntil = Extensions(rules, now.Wall).Select(e => (DateTimeOffset?)e.Until).Max();
        return RuleEngine.Evaluate(rules, now.Wall, TimeZoneInfo.Local, [.. played], IsPlaying, extendedUntil);
    }

    /// <summary>Extensions of this week. One that was used right before Monday can still last.</summary>
    private IReadOnlyList<Extension> Extensions(RuleSet rules, DateTimeOffset now) =>
        store.FindExtensions(RuleEngine.WeekStart(rules, now, TimeZoneInfo.Local) - TimeSpan.FromDays(1));

    private void SetAlarm(DateTimeOffset? time, DateTimeOffset now)
    {
        if (time is { } moment)
        {
            alarm.Set(moment - now > s_shortestWait ? moment - now : s_shortestWait);
        }
        else
        {
            alarm.Stop();
        }
    }

    private static DateTimeOffset? Earliest(DateTimeOffset? first, DateTimeOffset? second) => first is null || second < first ? second : first;

    private static bool AreSame(DateTimeOffset? first, DateTimeOffset? second) =>
        first is { } a && second is { } b ? (a - b).Duration() <= s_sameDeadline : first is null && second is null;
}
