<div align="center">

# Balancer

**Gaming time control for Windows that you set up for yourself.**

Play when you planned to, stop when you meant to, and see where the hours go.

[![CI](https://github.com/ArturSharafutdinov/balancer/actions/workflows/ci.yml/badge.svg)](https://github.com/ArturSharafutdinov/balancer/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
![Platform: Windows](https://img.shields.io/badge/platform-Windows-0078D4)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)

</div>

> [!NOTE]
> Balancer is in early development. There are no releases yet. The repository contains
> a background agent that records game sessions and applies the rules, and an interface where you set the rules
> and see how much you play. All planned screens are in the [design](design/README.md), and the landing page is in the [site](site/README.md) folder.

## Why

Most playtime limiters are built for parents. Balancer is for adults who enjoy games and find it hard to
stop on time. It does not try to be unbreakable. It puts enough friction between an impulse and a launch
for the impulse to pass.

## What it will do

| | Feature | Status |
|---|---|---|
| 🎮 | Record game sessions without polling | Works |
| 📅 | Allow Steam and games only during the hours you choose | Works |
| ⏳ | Daily and weekly limits | Works |
| 🔔 | Warn 10 minutes before the end, then close the game | Works |
| ➕ | A limited number of session extensions | Works |
| 💬 | Show a reason and something else to do instead of a blocked game | Works, with your own messages or the ones included |
| 🔒 | Apply looser rules only after 24 hours, and stricter ones at once | Works |
| 📊 | Statistics per game, including how often you stopped on your own | Works, with export to CSV |
| 💾 | Back up and restore rules, messages and statistics in one file | Works |

The full list is in the [requirements](docs/requirements.md), and the order of work is in the [roadmap](docs/roadmap.md).

## Principles

- **No work without a reason.** The background agent sleeps until Windows reports an event.
- **Friction, not a prison.** You stay the administrator of your own computer.
- **Your data stays with you.** No telemetry, no accounts, no network access.
- **No shaming.** Messages remind you of your goals and never scold.

## How it works

A small native agent runs in the background. It waits for Windows events instead of checking the process
list on a timer. The interface is a separate program that uses memory only while it is open.
See the [architecture](docs/architecture.md) for details and the [decisions](docs/decisions.md) for the reasons.

## Tests

Every change is tested on GitHub: 525 automated tests, then a real installation, update and removal on a clean
Windows machine. The tests use a made-up Steam client and never touch the real one. They run 94% of the code,
without counting generated code.

## Build from source

You need Windows 10 or 11, the [.NET SDK 11](https://dotnet.microsoft.com/download), the .NET 10 runtime, and
Visual Studio or its Build Tools with the **Desktop development with C++** workload.

```powershell
dotnet build
dotnet test
./build/publish-agent.ps1
```

To build one installer with everything inside, install [Inno Setup 6](https://jrsoftware.org/isinfo.php) and run:

```powershell
./build/build-installer.ps1
```

To see what the agent sees, run it with `--probe`, then start and close a Steam game. It records and closes nothing:

```powershell
./artifacts/agent/Balancer.Agent.exe --probe
```

The interface has every planned page. It needs the background agent to save rules and messages and to record sessions.
These commands open it, and the warning and block windows with sample data:

```powershell
dotnet run --project src/Balancer.App
dotnet run --project src/Balancer.App -- --sample warning
dotnet run --project src/Balancer.App -- --sample schedule
```

Other sample windows are `limit` and `time-up`.

## License

[MIT](LICENSE). Balancer is not affiliated with Valve or Steam.
