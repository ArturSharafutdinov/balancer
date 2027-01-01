namespace Balancer.Agent.Enforcement;

/// <summary>Why a window tells the user that games are closed.</summary>
internal enum ClosedReason
{
    Schedule,
    DailyLimit,
    WeeklyLimit,
    TimeUp,
}

/// <summary>What the agent does to other programs. Tests replace it, so they never close anything.</summary>
internal interface IDesktop
{
    /// <summary>Finds running processes of a program, or of all programs inside a folder.</summary>
    IReadOnlyList<int> FindProcesses(string path);

    /// <summary>Asks a process to close its windows, as if the user had clicked the cross.</summary>
    void AskToClose(int processId);

    /// <summary>Ends a process at once.</summary>
    void Terminate(int processId);

    /// <summary>Asks the Steam client to exit.</summary>
    void AskSteamToExit();

    /// <summary>Tells whether a process started together with Windows and not by the user.</summary>
    bool StartedWithWindows(int processId);

    /// <summary>Shows the card with the time left.</summary>
    void ShowWarning();

    void CloseWarning();

    bool IsWarningOpen { get; }

    /// <summary>Shows the window that explains why games are closed.</summary>
    /// <param name="reason">The reason.</param>
    /// <param name="program">What was closed, or null for Steam.</param>
    void ShowClosed(ClosedReason reason, string? program);

    /// <summary>Starts the agent with Windows, or stops doing so.</summary>
    void SetAutostart(bool isOn);
}

/// <summary>Wakes the event loop at a chosen time.</summary>
internal interface IAlarm
{
    void Set(TimeSpan due);

    void Stop();
}
