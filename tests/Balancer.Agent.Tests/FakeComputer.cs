using Balancer.Agent.Enforcement;
using Balancer.Agent.Tracking;
using Balancer.Core.Sessions;
using Balancer.Core.Steam;

namespace Balancer.Agent.Tests;

/// <summary>Programs, windows and clocks that exist only in memory. Nothing happens by itself: time moves with <see cref="Pass(TimeSpan)"/>.</summary>
internal sealed class FakeComputer : IGameEnvironment, IGameCatalog, IDesktop, IAlarm
{
    public static readonly SteamApp Tf2 = new(440, "Team Fortress 2", @"C:\Games\TF2");
    public const string Tf2Path = @"C:\Games\TF2\tf.exe", MinecraftPath = @"C:\Minecraft\Minecraft.exe";

    private readonly Dictionary<int, Process> _processes = [];
    private readonly Queue<Action> _events = new();
    private int _lastId = 100;
    private DateTimeOffset? _alarm;

    private sealed record Process(string Path, DateTime StartUtc)
    {
        public bool IsStubborn { get; init; }

        public bool IsProtected { get; init; }

        public List<Action> Watchers { get; } = [];
    }

    /// <summary>Thursday, 20:00 in the time zone of this computer.</summary>
    public Moment Now { get; private set; } = new(new DateTimeOffset(new DateTime(2027, 1, 14, 20, 0, 0)), TimeSpan.FromHours(3));

    public int ForegroundProcessId { get; set; }

    public HashSet<string> BlockedPrograms { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Called when the alarm rings.</summary>
    public Action Alarm { get; set; } = () => { };

    public Action SteamAskedToExit { get; set; } = () => { };

    public bool SteamStartedWithWindows { get; set; }

    /// <summary>What the agent did to other programs, in order.</summary>
    public List<string> Log { get; } = [];

    public bool IsWarningOpen { get; set; }

    public bool? Autostart { get; private set; }

    public DateTimeOffset? AlarmAt => _alarm;

    public int Start(string path, bool isStubborn = false, bool isProtected = false)
    {
        _processes.Add(++_lastId, new Process(path, Now.Wall.UtcDateTime) { IsStubborn = isStubborn, IsProtected = isProtected });
        return _lastId;
    }

    public void Exit(int processId)
    {
        if (_processes.Remove(processId, out Process? process))
        {
            foreach (Action watcher in process.Watchers)
            {
                _events.Enqueue(watcher);
            }
        }
    }

    public bool IsRunning(int processId) => _processes.ContainsKey(processId);

    public void Pass(double minutes) => Pass(TimeSpan.FromMinutes(minutes));

    public void Pass(TimeSpan time)
    {
        DateTimeOffset end = Now.Wall + time;
        HandleEvents();
        while (_alarm is { } alarm && alarm <= end)
        {
            Move(alarm - Now.Wall);
            _alarm = null;
            Alarm();
            HandleEvents();
        }

        Move(end - Now.Wall);
    }

    public void RestartWindows()
    {
        _processes.Clear();
        Now = new Moment(Now.Wall.AddMinutes(5), TimeSpan.FromMinutes(1));
    }

    /// <summary>Changes the clock without any time passing.</summary>
    public void SetClock(DateTimeOffset time) => Now = Now with { Wall = time };

    public string? GetPath(int processId) => _processes.GetValueOrDefault(processId)?.Path;

    public IReadOnlyList<int> FindProcesses(string path) =>
        [.. _processes.Where(p => p.Value.Path.Equals(path, StringComparison.OrdinalIgnoreCase) || p.Value.Path.StartsWith(path + @"\", StringComparison.OrdinalIgnoreCase)).Select(p => p.Key)];

    public DateTime? GetStartTimeUtc(int processId) => _processes.GetValueOrDefault(processId)?.StartUtc;

    public IDisposable? WatchExit(int processId, Action exited)
    {
        if (!_processes.TryGetValue(processId, out Process? process))
        {
            return null;
        }

        process.Watchers.Add(exited);
        return new Watch(() => process.Watchers.Remove(exited));
    }

    public SteamApp? FindApp(uint appId) => appId == Tf2.AppId ? Tf2 : null;

    public SteamApp? FindAppByExecutable(string path) => path.StartsWith(Tf2.InstallDirectory + @"\", StringComparison.OrdinalIgnoreCase) ? Tf2 : null;

    public bool IsBlockedProgram(string path) => BlockedPrograms.Contains(path);

    public void AskToClose(int processId)
    {
        Process process = _processes[processId];
        Log.Add($"close {Path.GetFileName(process.Path)}");
        if (!process.IsStubborn)
        {
            Exit(processId);
        }
    }

    public void Terminate(int processId)
    {
        Log.Add($"terminate {Path.GetFileName(GetPath(processId) ?? "steam.exe")}");
        if (_processes.TryGetValue(processId, out Process? process) && !process.IsProtected)
        {
            Exit(processId);
        }
    }

    public void AskSteamToExit()
    {
        Log.Add("exit steam");
        _events.Enqueue(SteamAskedToExit);
    }

    public bool StartedWithWindows(int processId) => SteamStartedWithWindows;

    public void ShowWarning()
    {
        Log.Add("warning");
        IsWarningOpen = true;
    }

    public void CloseWarning() => IsWarningOpen = false;

    public void ShowClosed(ClosedReason reason, string? program) => Log.Add($"window {reason} {program ?? "Steam"}");

    public void SetAutostart(bool isOn) => Autostart = isOn;

    public void Set(TimeSpan due) => _alarm = Now.Wall + due;

    public void Stop() => _alarm = null;

    private void HandleEvents()
    {
        while (_events.TryDequeue(out Action? action))
        {
            action();
        }
    }

    private void Move(TimeSpan time) => Now = new Moment(Now.Wall + time, Now.Awake + time);

    private sealed class Watch(Action stop) : IDisposable
    {
        public void Dispose() => stop();
    }
}
