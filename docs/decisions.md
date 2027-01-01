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

## Open questions

1. The remaining items marked **[P]** in the [requirements](requirements.md).

## Name

**Balancer.** The owner knows that other apps and services use the same name and considers this acceptable for a personal non-commercial project. All names suggested in the two earlier rounds were rejected.

- Add an explanation in public descriptions, for example "Balancer: gaming time control for Windows". A single word is hard to find in search.
- Do not use images, logos, music or text from the game.
- Trademarks have not been checked.
