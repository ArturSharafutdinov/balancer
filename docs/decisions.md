# Decisions

## Accepted

The technical decisions were proposed by Claude, and the project owner did not object. They are cheapest to revisit before stage 1.

| Date | Decision | Reason | Rejected |
|---|---|---|---|
| 2027-01-01 | A background agent and a separate interface | The agent stays light, and the interface can be as rich as needed | A single tray program |
| 2027-01-01 | Windows events instead of polling | No load when idle | Checking the process list on a timer |
| 2027-01-01 | C# and .NET 10 for both parts | One language and shared rule code; LTS is supported until 2028-11-14 | Rust for the agent: a second language to save a few MB |
| 2027-01-01 | WPF interface with WPF-UI and LiveCharts2 | Open licenses, Windows 11 look, mature tools | Electron: too heavy |
| 2027-01-01 | Configurable session extensions | Owner's choice | — |
| 2027-01-01 | Loosening the rules takes 24 hours, tightening is immediate | Owner's choice: the schedule cannot be changed on impulse | — |
| 2027-01-01 | Both a daily and a weekly limit | Owner's choice | Weekly only |
| 2027-01-01 | A game cannot be started during blocked time; only a running session can be extended | Owner's choice | Emergency access |
| 2027-01-01 | When the limit is used up, all of Steam is closed | Owner's choice | Closing only the games |
| 2027-01-01 | Statistics include the share of sessions the user ended on their own | Owner's choice | An observation week, a plan for each session |
| 2027-01-01 | The name is Balancer | Owner's choice: named after a boss from Elden Ring Nightreign | See [Name](#name) |
| 2027-01-01 | Public repository at <https://github.com/ArturSharafutdinov/balancer> | Owner's choice | — |
| 2027-01-01 | MIT license | Owner's choice | GPL-3.0, no license |
| 2027-01-01 | All development, documentation and commits are in English | Owner's choice | — |
| 2027-01-01 | One feature or substantial change is one commit, pushed straight to `main` after the build and tests pass locally | Owner's choice | A pull request for each feature |
| 2027-01-01 | Personal data stays out of git | The repository is public | — |
| 2027-01-01 | For the daily limit, a new day starts at 06:00 by default, and the time can be changed | Owner's choice | Midnight, 05:00 |
| 2027-01-01 | A saved change that both loosens and tightens the rules takes effect as a whole after 24 hours | Owner's choice: only one schedule is in force at a time | Applying the stricter part at once |
| 2027-01-01 | A pending loosening can be cancelled before it takes effect | Owner's choice | — |
| 2027-01-01 | The first version of Statistics has one chart, time played, for this week or the last 30 days | Owner's choice | A 12-week period, a chart of sessions the user ended |
| 2027-01-01 | Turning off autostart, moving the start of the day and restoring looser rules from a backup also wait 24 hours | Owner's choice: otherwise these settings bypass the delay | Applying them at once |
| 2027-01-01 | A message has a reason and an activity, and messages can be added by hand or imported from a file | Owner's choice | A plain list of texts without an activity |
| 2027-01-01 | Messages are imported from a text file: two lines for each message, an empty line between messages | Owner's choice: easy to write by hand or with any AI | — |
| 2027-01-01 | Interface texts are short: no articles in labels, titles and buttons, no "your" unless needed, one term for one thing (Schedule, Rules, Allowed, Blocked) | Owner's choice: the first texts were wordy | Full sentences in labels |
| 2027-01-01 | The Windows icon uses the same full drawing at every size | Owner's choice | A simplified drawing up to 24 px |
| 2027-01-01 | The emblem has no background, in the app and in the Windows icon | Owner's choice | A dark square behind the emblem |
| 2027-01-01 | A dark emblem is used on the light Windows theme: figure `#1F3A44`, gold `#A8741A` | Owner's choice: the cream figure disappears on light surfaces | A dark outline, a black or a brown figure |
| 2027-01-01 | The warning shows the time left, one line that suggests quitting and two buttons, and clicking them does not minimize the game | Owner's choice: the first version was overloaded | Hotkeys, closing time and a reason in the warning |
| 2027-01-01 | The interface is in English and Russian from the start, with a switch in Settings | Owner's choice | English only until publication |
| 2027-01-01 | One installer with everything inside, built with Inno Setup | Owner's choice: an ordinary `.exe` that needs nothing else. Inno Setup is free and already present on GitHub runners | Requiring .NET, a zip archive |
| 2027-01-01 | An extension works for every reason a session ends, including a limit, and unused extensions expire | Owner's choice | Extensions only for the schedule |
| 2027-01-01 | Each limit can be turned off, play time counts only while a game is running, and the week starts on Monday | Owner's choice | Counting the time Steam is open |
| 2027-01-01 | A game gets 30 seconds to close normally before its process is terminated | Owner's choice: it can save progress | Terminating at once |
| 2027-01-01 | Steam that starts by itself at sign-in is closed without a window; other attempts are recorded | Owner's choice | — |
| 2027-01-01 | The first rules apply at once, and nothing is blocked before that | Owner's choice | — |
| 2027-01-01 | Games started from the Steam folder without Steam are blocked too | Owner's choice: otherwise the rules are easy to get around | — |
| 2027-01-02 | The first saved change applies at once on each page separately: Schedule, Rules, Settings | Owner's choice: after the schedule had been saved, the first setup of the rules already waited 24 hours | Only the very first change |
| 2027-01-02 | Removing the whole schedule has its own button and waits 24 hours | Owner's choice: an empty schedule blocks everything, so there was no way back to playing at any time | Setting every day to 24 hours |
| 2027-01-02 | The app asks about unsaved changes before its window closes | Owner's choice | Losing them, saving without a question |
| 2027-01-02 | Balancer and programs from the Windows folder cannot be blocked | Owner's choice: closing Explorer would harm the computer | A warning only |
| 2027-01-02 | The daily and weekly limits are turned off with a switch next to the value | Owner's choice | Zero as "no limit" |
| 2027-01-02 | Rows of the schedule always start at 06:00 | Owner's choice: the picture of the week stays the same when the start of the day is changed | Starting at the time from Settings |
| 2027-01-02 | The first setup without waiting is possible only for 24 hours after the very first rules | Owner's choice: an unused page could otherwise turn off autostart at once months later | No time limit |
| 2027-01-02 | Launches shorter than a minute do not count as sessions in Statistics | Owner's choice: nobody has played, but they would lower the average and raise the share of sessions the user ended | Counting every launch |
| 2027-01-02 | Changes of messages are saved at once, every language has its own messages, and deleting can be undone | Technical choice: messages do not affect the rules, and a neutral message in another language is not the same message | A Save button, one set of messages for all languages |
| 2027-01-02 | A message does not come back until half of the others in its set have been shown | Owner's choice: the same text soon stops working | A random message every time |
| 2027-01-02 | Restoring a backup replaces rules and messages but only adds history | Technical choice: replacing the history would give back time that has already been played, and sessions recorded after the backup would be lost | Replacing everything, asking about every part |
| 2027-01-02 | A backup is a copy of the database, made by the interface and restored by the agent | The interface may only read the database. A copy needs no second format, and an old backup is updated by the same migration steps | JSON with all tables |
| 2027-01-02 | Steam autostart is turned off the way Task Manager does it, and only after the user presses the button | Technical choice: the entry of Steam stays, and the user can turn it on again in Windows settings | Deleting the value of Steam from the `Run` key |

## Open questions

1. The remaining items marked **[P]** in the [requirements](requirements.md).

## Name

**Balancer.** The owner knows that other apps and services use the same name and considers this acceptable for a personal non-commercial project. All names suggested in the two earlier rounds were rejected.

- Add an explanation in public descriptions, for example "Balancer: gaming time control for Windows". A single word is hard to find in search.
- Do not use images, logos, music or text from the game.
- Trademarks have not been checked.
