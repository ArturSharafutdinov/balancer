# Architecture

## Processes

| Process | When it runs | Purpose | Technology |
|---|---|---|---|
| **Agent** | Always | Tracking, rules, closing games, writing to the database | C#, .NET 10, Native AOT, Win32 |
| **App** | While the user has it open | Statistics and settings | C#, .NET 10, WPF |
| **App `--popup`** | While the window is open | Block or warning window | The same `App`, started by the agent |
| **Service** (stage 4) | Always | Restarting the agent, storing the rules | Windows service |

The agent has no interface, so memory is spent on WPF only while a window is open.

```
Steam / game ──Windows events──► Agent ──writes──► SQLite
                                  ▲  │               │
                 commands (pipe)  │  └─starts─► App --popup
                                  │                  │
                                 App ◄───reads───────┘
```

**Single-writer rule:** only the agent writes to the database. `App` reads it directly and sends changes as commands over a named pipe. This means the delay on loosening the rules cannot be bypassed from the interface, and in stage 4 the rules can move to the service without reworking `App`. `App` itself stores only two files that do not affect the rules: `app.json` with settings of the interface, such as the language and the answer about Steam autostart, and `recent-messages.json` with the messages shown last.

## Tracking

The agent waits in a single `MsgWaitForMultipleObjectsEx` loop. There is no periodic timer when idle.

| Event | Source |
|---|---|
| Steam started or closed | `RegNotifyChangeKeyValue` on `HKCU\Software\Valve\Steam`, value `ActiveProcess\pid` |
| Steam game started or closed | Same key, values `RunningAppID` and `Apps\<id>\Running` |
| A user-added `.exe` or a game bypassing Steam started | `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` and the process path |
| Game process exited | Waiting on the process handle |
| Schedule or limit boundary | One waitable timer set to the nearest deadline |
| Sleep, lock, clock change | `WM_POWERBROADCAST`, `WM_WTSSESSION_CHANGE`, `WM_TIMECHANGE` |
| Command from `App` | Named pipe, carried out in the same loop |

**Checked on the development machine on 2027-01-01 by reading the registry:** the values exist; `ActiveProcess\pid` matched the PID of the running `steam.exe`; `RunningAppID` is 0 when no game is running; `Apps\<id>` keys have `Running`, but only some games have `Name`. Valve does not document these keys, so only `SteamRegistry` reads them.

**Crashes.** A Steam client that crashes may leave its values in the registry. The agent therefore ignores them unless the stored PID belongs to a running `steam.exe`, and it also waits on that process.

**Idle cost of the prototype,** measured on 2027-01-01 next to a running Steam client without a game: no wake-ups and no measurable CPU time in 30 seconds, 9.3 MB working set, 2.9 MB private memory, 1.5 MB executable. With SQLite and session recording: no CPU time in 30 seconds, 11.7 MB working set, 3.5 MB private memory, 2.6 MB executable and a 2.0 MB SQLite library. With the rules and the named pipe: no CPU time in 5 seconds, 14.5 MB working set, 4.7 MB private memory, 4.1 MB executable. The agent answers a command in 1 to 4 ms.

**Game processes.** The agent uses the AppID to find `appmanifest_<id>.acf` and reads `installdir` and `name` from it. It then takes one snapshot of the process list and selects the processes whose path is inside the game folder. All libraries are listed in `steamapps\libraryfolders.vdf`.

**Time.** Durations are measured with `QueryUnbiasedInterruptTime`, which is not affected by clock changes and does not include sleep. While a game is running, the agent saves the current session every 5 minutes. This is the only periodic timer. Windows may delay it by 30 seconds to combine it with other wake-ups.

**Sessions.** A session consists of segments, periods without sleep or clock changes. On every save the agent compares how far the wall clock and the sleep-free clock have moved. If they differ by more than 2 seconds, it starts a new segment. It also saves right before sleep, right after waking up and after a clock change, so no special cases are needed. Segments make it possible to divide play time between days correctly even if the computer slept during the game or the start of the day is changed later.

**Restarts.** If the agent stops during a game, the session stays unfinished in the database. When the agent starts again, it continues the session if the same game process is still running. The sleep-free clock also covers the time without the agent. Otherwise the session ends at its last save with the reason `Unknown`. Signing out or shutting down during a game ends the session with the reason `User`.

**Active window.** Windows does not report every change of the active window. In a test, a firewall prompt took the foreground back from a starting game without an event. The agent therefore looks at the active window again on every save, so a missed change distorts the foreground time by 5 minutes at most. The duration of the session does not depend on it.

**Checked with a real game** on 2027-01-01 with S.T.A.L.K.E.R. 2 in full screen: the agent noticed the start at once and the end 2 seconds after the process had ended, when Steam updated its state. The session continued after the agent was restarted during the game.

**Programs that Steam does not report.** When a window becomes active, the agent compares its process with the blocked programs and with the folders of Steam games. If it matches, the agent waits on the process handle until it exits. When a launcher exits but the game has another process, the agent waits on that one. A game that runs both ways is one session. If two games run at once, only the first one is recorded until it ends, so time is never counted twice. A program that is added to the rules while it is open is noticed right away if it is in front, otherwise when its window becomes active.

**Agent commands.** `Balancer.Agent.exe` without arguments runs in the background, and a second copy exits at once. `--stop` asks the running agent to stop and waits for it. `--probe` opens a console that prints what the agent sees and records nothing. Starts, stops and errors are written to `agent.log` in the data folder, without names of games.

## Rules

The rule logic is in `Balancer.Core/Rules`. It consists of pure functions that make no Windows calls and are covered by unit tests.

```
allowed   = (within schedule AND day remaining > 0 AND week remaining > 0) OR now < extended_until
deadline  = min(end of the continuous interval, day remaining, week remaining)
extension:  extended_until = deadline + M minutes, if a game is running and extensions are left
```

- `RuleSet` holds all rules. A missing schedule means no restriction by time of day, an empty one means that playing is never allowed.
- `RuleEngine` answers whether playing is allowed, when that ends and why, and when it is allowed again. The deadline takes into account that a new day or week gives a new limit, and that playing can be allowed anyway when an extension ends. The limits move the deadline only while a game is running.
- `RuleBook` holds the rules in force and the changes that wait for 24 hours. A change is stored as the rules before and after it, and only the difference is applied. So a window that was opened earlier cannot undo a newer change, and changes of different settings wait independently. A new change of a setting replaces the waiting one.
- The first setup applies at once for two groups of rules: those of the Rules page and those of the Settings page (`RuleGroups`). A group counts as set up when any version of the rules had other values than the defaults. `RuleStore` finds this in the saved versions, so returning to the defaults does not allow a second "first" setup. 24 hours after the first saved version (`RuleBook.FirstSavedAt`), this exception ends for both groups.
- `BlockedPrograms` tells which programs cannot be added: Balancer, Steam and everything in the Windows folder. The interface explains the reason, and the agent refuses such a command as well.
- The schedules are compared minute by minute over the week, so splitting or joining intervals is not a loosening.

### Enforcement

`RuleEnforcer` in the agent compares what is running with the rules. It does so when Steam or a game starts or stops, when a command arrives, after sleep and clock changes, and at a time it chooses itself. One waitable timer is set to the nearest of these moments: the warning, the deadline, a waiting change that takes effect, the next step of closing. The timer is off when nothing of this is expected, so the agent still does not wake up when idle.

**Closing.** Games are closed first: `WM_CLOSE` to their windows → 30 seconds → `TerminateProcess`. Then Steam: `steam.exe -shutdown` → 30 seconds → `TerminateProcess`. A game that Steam starts in the meantime is closed too. If something cannot be closed, for example because it runs as administrator, the agent writes that to the log and tries again only when something changes.

**Windows.** An attempt to play during blocked time opens the block window at once and is recorded. When time runs out, the window appears after the game has closed. A game that is blocked at its start has no session. If Steam started within two minutes after the user signed in to Windows, it is closed silently.

**Commands.** `App` connects to the pipe `Balancer.Agent.<Windows session>`, sends one line of JSON and receives one line. Only processes of the same user can connect.

| Command | What the agent does |
|---|---|
| `status` | Returns the deadline of the running game and the extensions that are left. The next three commands return the same |
| `extend` | Extends the running session, if its warning is due and extensions are left |
| `save` | Takes the rules before and after the change, checks them and applies or delays the difference |
| `cancel` | Cancels a waiting change by its ID |
| `saveMessages` | Replaces all messages of one set in one language after checking them. Returns only whether it worked |
| `restore` | Restores a backup from a file, see [Backup and export](#backup-and-export). Returns only whether it worked |

The types are in `Balancer.Core/Commands`, together with the client.

**Autostart** is the value `Balancer` of the `Run` registry key. The installer creates it. The agent changes it when the rule changes and removes it at its start if the rules turn it off, because an update of the app creates it again.

**Steam autostart.** If Steam starts with Windows, the Overview page offers to turn this off. `SteamAutostart` in `App` writes the value `Steam` of `Explorer\StartupApproved\Run`, as Task Manager does: the byte 3 and the time. Microsoft does not document this format. The value of Steam in the `Run` key stays. The answer is remembered in `app.json`. Tests use a temporary key, and the button was not pressed for the real Steam client.

**Warning over a game:** the card is a topmost window with `WS_EX_NOACTIVATE`. It is shown with `SW_SHOWNOACTIVATE` and answers `WM_MOUSEACTIVATE` with `MA_NOACTIVATE`, so a click on its buttons leaves the game active and the game is not minimized. The card updates the number with a timer that fires once a minute, only while the card is open and only in `App`.

Checked on 2027-01-01 with simulated mouse clicks over S.T.A.L.K.E.R. 2 in full screen: the card was visible on top, and the game stayed active and was not minimized when the card appeared and after both buttons. The check used the loading screens, so gameplay, where the game controls the cursor, still has to be checked, see risk 3. A borderless test window also kept receiving key presses. A debug build shows the card in about 0.65 seconds and uses 53 MB of private memory while the card is open.

## Data

Data is stored in `%LOCALAPPDATA%\Balancer\`. For development, the `BALANCER_DATA_DIR` environment variable overrides this folder.

| Table | Contents |
|---|---|
| `games` | Source (Steam or exe), AppID or path, name |
| `sessions` | Game, start and last save in UTC, time zone offset, sleep-free clock at the last save, duration, foreground time, end reason (empty while the game is running) |
| `session_segments` | Session, number, start in UTC, duration |
| `rule_sets` | Every version of the rules as JSON, time effective. The last one is in force, the older ones tell which rules were set up before and when the first rules were saved |
| `rule_changes` | Changes that wait for 24 hours: time effective, rules before and after as JSON |
| `extensions` | Time used, end of the added time |
| `block_events` | Attempts to play: time, time zone offset, what was launched, what blocked it |
| `message_sets` | Language, name of the set, all its messages as JSON: reason, activity, enabled. Only sets that the user has changed are here |
| `settings` | Everything else |

`settings` is planned, the other tables exist. `Balancer.Data` contains the only code that works with the database. The schema version is in `PRAGMA user_version`, and each new version is a new migration step.

End reasons: `User` (the user stopped on their own), `Schedule`, `DailyLimit`, `WeeklyLimit`, `Unknown` (Steam crashed or the agent was not running). If the game is closed after the warning but before the deadline, the reason is `User`.

Rules are stored as versions, so past statistics can be compared with the limit that applied at the time.

**Checked with a real game** on 2027-01-01 with S.T.A.L.K.E.R. 2 in full screen, a limit of 45 seconds and an extension of 15 seconds. The card appeared on time, a click extended the session and left the game active, the game closed by itself within 4 seconds after the deadline, and the window followed. The next start of the game was recorded as an attempt and opened the window about 9 seconds after the request, when the game showed its own window. The game did not react to `WM_CLOSE` while it was loading and was terminated.

**Checked with the real Steam client** on the same day, with the published agent and rules that allow no time at all. A running client closed about 4 seconds after the rules were saved. A client started during blocked time was recorded as an attempt and closed about 2 seconds after its start. Both times `-shutdown` was enough, nothing was terminated. Afterwards Steam started and signed in as usual. Not checked: a client that is downloading or updating itself.

### Messages

The app comes with neutral messages in `src/Balancer.App/Messages/<language>/<set>.txt`. The format is the one for imported files: two lines for each message, the reason and the activity, and an empty line between messages. The sets are `OutsideSchedule`, `LimitReached` and `EndOfSession`.

- **Storage.** Until the user changes a set, it has the neutral messages and is not in the database. The first change saves the whole set, and from then on an update of the app does not change it. Every language has its own sets, so after a switch of the language the messages of that language are shown.
- **Block window.** It shows a random message from those that are on, except for the ones shown last: `MessageRotation` leaves out half of the set. If there are none, it shows only the cause, the timeline and the time.
- **Messages page.** It opens from Settings. There is no Save button: a switch, a deletion and an import are sent to the agent at once, and a text when its editor closes. The changes of a set wait for each other, and the page shows only what the agent has saved. If that fails, the editor stays open or the switch returns. Messages are not rules, so nothing waits 24 hours.
- **Unsaved text.** If a message is open and its text has changed, the window asks about it before closing, as it does for the rules.
- **Undo.** Deleting and importing can be undone until the next change.
- **Import.** `MessageFile` reads up to 1 MB in UTF-8 or UTF-16 and otherwise in the encoding of Windows, because older versions of Notepad save Russian texts this way. Known messages are skipped, and so are those with a line longer than 200 characters. The page tells how many were too long.
- **Long lists.** Only the visible lines have elements, so a set can have a thousand messages.
- **Check with the real agent.** On 2027-01-02 the real window and the published agent ran together on a temporary data folder, in English and in Russian. Editing, turning off, importing through the Windows file dialog and the block window with the saved messages worked, and the keyboard moved into an opened message and back. Export was checked only by tests.

### Message pack format

This format with all the sets in one file is a proposal.

```json
{
  "schema": 1,
  "name": "default-en",
  "locale": "en",
  "messages": [
    {
      "id": "example-1",
      "trigger": "outside_schedule",
      "reason": "You can still spend this evening the way you planned this morning.",
      "action": "Open your notes and read one page.",
      "minutes": 10
    }
  ]
}
```

`trigger` values: `outside_schedule`, `limit_reached`, `session_end`.

### Backup and export

A backup (`.balancer`) is a copy of the database with one more table, `backup`, that tells when it was made. `BackupFile` makes, recognizes and restores it.

- **Making.** The interface does this itself with `VACUUM INTO`, which only reads the database and works while the agent writes.
- **Restoring.** The interface checks the file and asks the user, then sends the path to the agent. The agent works with its own copy of the file: it brings the copy to the current version of the tables and leaves the original as it is.
- **Rules** go through `RuleBook.Save`, as if the user had changed them by hand, so a backup is no way around the delay. They also replace the changes that wait.
- **Messages** are replaced. A set that is not in the backup had the neutral messages then and gets them back.
- **Sessions, extensions and attempts** are only added. A session is known by its game and start, so restoring twice changes nothing more. A session that was running when the backup was made gets the end reason `Unknown`. Damaged rows and times in the future are left out.
- **Export.** `SessionExport` writes CSV with the list and decimal separators from the regional settings of Windows, because spreadsheets expect them.

Checked on 2027-01-02 with the real window and the published agent on a temporary data folder, in English and Russian: saving, exporting and restoring through the Windows file dialogs. Sessions deleted in between came back, and a looser limit waited. Restoring 8,000 sessions took less than 0.1 seconds.

## Editing the rules

The Schedule, Rules and Settings pages are in `src/Balancer.App`, in the folders of the same names. Each has a view model derived from `RulesPage`, which keeps the unsaved changes and shows one line about them at the bottom of the page.

- **Reading.** `AgentRules` reads the rules from the database when the window opens, whenever it becomes active and after every command. There is no timer. If the database cannot be read, editing is off and the page offers to try again.
- **What is shown.** The pages show the rules together with the waiting changes (`RuleBook.Planned`), so a waiting value is not entered twice. The line at the bottom tells when it takes effect and has the button that cancels it.
- **Saving.** A page sends `save` with the rules before and after the change, and only its own rules differ. Whether the change will wait is calculated before saving with the same `RuleBook.Save` that the agent uses.
- **Failures.** The agent has 3 seconds to answer. If it does not answer or refuses, the input stays and can be saved again. The interface then reads the rules once more, because the agent may have saved them although its answer was lost.
- **Closing.** If pages have unsaved changes, `MainWindow` shows `UnsavedWindow` before it closes. Saving goes page by page. If a page cannot be saved, the window stays open on that page. While a command is running, the window waits for the answer and then closes. When Windows shuts down, nothing is asked and unsaved changes are lost.
- **Check with the real agent.** On 2027-01-02 the real window and the published agent ran together on a temporary data folder. These steps worked: the first save on a page, a change that waits 24 hours and cancelling it, removing the schedule, refusing Explorer as a blocked program, saving while the agent was stopped and again after its start, and all three answers to the question about unsaved changes. Drawing hours with a real mouse was not checked.
- **Schedule grid.** A row lasts from 06:00 to 06:00, so an evening that ends after midnight is one piece. `ScheduleDays` in `Core` converts between the rows and the intervals. An interval that goes past 06:00 is shown as two pieces, which allow the same minutes. The rows do not move when the start of the day is changed in Settings.

## Overview and Statistics

`Balancer.Core/Statistics` does the calculations and is covered by unit tests: `DayOverview` describes the current day, `PlayStatistics` adds up a week or a month. The pages in `src/Balancer.App/Overview` and `src/Balancer.App/Statistics` turn the results into texts and pictures.

- **Reading.** `AgentRules.ReadHistory` reads the sessions of the last 60 days, the last 20 sessions and the extensions of this week, directly from the database. This happens together with every reading of the rules and once a minute, right after the minute changes. This timer is in `App`, works only while the window is open and not minimized, and stops with it. The agent does nothing for it. In an open window that nobody touched, no processor time was measured between two updates.
- **The running game.** The agent saves it every 5 minutes, so the interface adds the time since the last save itself (`Session.ContinueUntil`). A session without an end that has not been saved for more than 6 minutes was left by an agent that stopped together with the computer. It is shown with an unknown end.
- **Time left today** is what remains of the open hours or of the limits, whichever is less. An extension is added to it. The timeline shows the same: it ends at the limit if the limit comes before the schedule.
- **Periods.** A week lasts from Monday to Sunday, and "last month" is the last 30 days with today. Both use the start of the day from Settings. A session that goes over the border of two periods counts in both, each time with its own part of the time.
- **Short launches.** A launch shorter than a minute is not part of the number of sessions, the average and the share of sessions the user ended, and a game with no other launches is not in the table. Its time stays in the time played, because the limits count it as well. Recent sessions on Overview show every launch.
- **Full bar of the chart.** It is the daily limit. Without a limit, or if some day was longer, it is the longest day in whole hours. The text above the chart says which.
- **Lists.** `StableItems` changes only the lines that are different, so screen readers and the scroll position do not lose the others. The timeline and the chart draw themselves and describe their content in words for screen readers.
- **Check with the real agent.** On 2027-01-02 the real window, the published agent and a small test program ran together on a temporary data folder. The program appeared as a running game, its time grew without touching the window, and after its end the session was shown as ended by the user. A real Steam game was not checked on these pages.

## Interface texts

All texts are in `src/Balancer.App/Localization/Strings.resx` (English) and `Strings.<language>.resx`. Bindings made with `{l:Text Key}` update when the language changes, so no restart is needed. To add a language, translate the file and add a line to `Language.All`. A test checks that every translation has the same texts and placeholders as English.

## Repository structure

```
src/Balancer.Core             rules, models, VDF parsing; no Windows dependencies
src/Balancer.Data             SQLite database, shared by the agent and the interface
src/Balancer.Agent            background process
src/Balancer.App              WPF interface: settings, warning and block windows
tests/Balancer.Core.Tests     tests for Core
tests/Balancer.Data.Tests     tests for the database
tests/Balancer.Agent.Tests    tests for the agent
tests/Balancer.App.Tests      tests for the interface
build/                        scripts that publish the agent, build the installer and test it
design/                       mockups of the interface and their sources
site/                         landing page, plain HTML without a build step
docs/                         documentation
.github/workflows/            CI and release pipelines
```

| Workflow | When it runs | What it does |
|---|---|---|
| `ci.yml` | Push to `main`, pull request, manual run | Format check, build, tests; builds the installer, then installs and removes it |
| `release.yml` | Push of a `v*` tag such as `v0.1.0` | Runs the tests, builds and checks the installer and publishes a GitHub release. A manual run builds the installer without publishing it |

## Libraries

Versions and licenses were checked on NuGet on 2027-01-01. Exact versions are pinned in `Directory.Packages.props` once a project starts using the library.

| Library | Version | License | Purpose |
|---|---|---|---|
| WPF-UI | 4.3.0 | MIT | Windows 11 look |
| LiveChartsCore.SkiaSharpView.WPF | 2.2.0 | MIT | Charts |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | MVVM |
| Microsoft.Data.Sqlite | 11.0.1 (includes a .NET 10 build) | MIT | Database |
| Microsoft.Windows.CsWin32 | 0.3.382 | MIT | Win32 calls |

Test libraries, which are not shipped with the app:

| Library | Version | Purpose |
|---|---|---|
| xunit.v3 | 4.0.4 | Test framework |
| Microsoft.Testing.Extensions.CodeCoverage | 18.12.0 | Code coverage |

### Tests

- **Agent.** `AgentSettings` contains everything the agent shares with the computer: its instance name, data folder, Steam registry key and the functions that look at the Steam process. Tests replace all of it, so the whole agent runs in them without the real Steam client and without disturbing an installed agent.
- **Interface.** Windows open outside the screen, and the tests check their texts, buttons and the colours of the timeline. The tests share one WPF application and run one after another. `FakeAgent` answers commands through a real pipe and keeps the rules and messages in a temporary database, so saving is tested without the real agent. Hours are drawn with mouse messages sent straight to the test window, and the real mouse does not move.
- **Not covered by tests:** real changes of the foreground window, the console of `--probe`, the minimize and maximize buttons, and closing the window of another program. Testing them would take the focus away from the person at the computer.

To measure the coverage:

```powershell
dotnet test --coverage --coverage-output-format cobertura --results-directory TestResults
```

On 2027-01-02, 407 tests covered 94% of the lines, without generated code: `Core` over 99%, `Data` 100%, interface 94%, agent 89%.

If tests fail on CI, `build/show-failed-tests.ps1` shows their names and errors as annotations of the run, because logs can only be read after signing in to GitHub.

Tests run on Microsoft.Testing.Platform, which `global.json` selects: xunit.v3 4.x does not support the older VSTest runner on current SDKs.

### Build tools

The installer requires Inno Setup 6.7 or newer. Building requires .NET SDK 11.0 (11.0.100 or newer, set in `global.json`), the .NET 10 runtime and the C++ workload from Visual Studio, which Native AOT depends on.

As of 2027-01-01, the development machine has SDK 11.0.101, runtime 10.0.16, MSVC 14.52 and Windows SDK 10.0.26100. Trial WPF and Native AOT projects targeting `net10.0` build successfully. An empty Native AOT program has a 0.89 MB file and an 8 MB working set, of which 2.7 MB is private memory.

**Publishing the agent:** run `build/publish-agent.ps1`. On its own, `dotnet publish` with Native AOT fails with error MSB3073 if `vswhere.exe` is not in `PATH`. The script solves this by adding `%ProgramFiles(x86)%\Microsoft Visual Studio\Installer` to `PATH` while it runs.

## Installer

`build/build-installer.ps1` publishes both programs and packs them into `Balancer-Setup-<version>.exe` with Inno Setup 6. The interface is published with .NET inside, and the agent is native, so nothing has to be installed first. The installer is 48 MB, and the installed program takes about 140 MB.

| What | Where |
|---|---|
| Interface | `%LOCALAPPDATA%\Programs\Balancer` |
| Agent | `agent` folder inside it, so the two programs never share libraries |
| Autostart | `Balancer` value in the `Run` registry key of the current user |
| Data | `%LOCALAPPDATA%\Balancer`, kept during updates |

Before it replaces files, the installer stops the agent with `--stop`. It also saves the language chosen for the installation, unless the user already has one.

**First start.** The first start of new files took 2.7 to 8.5 seconds on the development machine, later ones about 0.65 seconds. The installer therefore runs `Balancer.exe --prepare`, which opens the window outside the screen and closes it. After that the first start also takes 0.65 seconds.

**Checks.** CI builds the installer, and `build/test-installer.ps1` installs it, updates it, starts both programs and uninstalls it on a clean machine. The package is not signed, so SmartScreen may warn about an unknown publisher.

## Risks and what to check in the prototype

| # | Question | Fallback |
|---|---|---|
| 1 | Do `RunningAppID` changes arrive immediately when a game starts and closes? **Answered:** yes, the end comes about 2 seconds after the process has ended | `Apps\<id>\Running`, then the foreground event |
| 2 | Do old values stay in the registry after Steam crashes? | Check the PID and the process start time |
| 3 | Is the warning visible on top of a full-screen game, can its buttons be clicked while the game controls the cursor, and does the game stay open after a click? **Partly answered:** yes on the loading screens of S.T.A.L.K.E.R. 2, not checked while the game controls the cursor | A sound; the buttons are used from the game's menu or pause screen |
| 4 | Can a game that runs as administrator be closed? Probably not | The service from stage 4 |
| 5 | How much memory does the agent use together with SQLite? **Answered:** 14.5 MB with the rules, see [Tracking](#tracking) | The system `winsqlite3.dll` |
| 6 | Can a sign-in task that restarts on failure be created without administrator rights? Not checked: the installer uses the `Run` registry key | — |
| 7 | How do antivirus software and SmartScreen react? | Code signing before publication |
| 8 | Bypassing the rules by changing the clock | Comparison with a monotonic clock, stage 4 |
| 9 | Does the real Steam client react to `-shutdown`, also while it is starting? | **Answered:** yes, within 2 to 4 seconds, see [Enforcement](#enforcement). Open for a client that is updating itself: it is terminated after the waiting time |
