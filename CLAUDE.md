# Instructions for Claude

Balancer is a Windows app that limits and tracks gaming time. Before working, read the [requirements](docs/requirements.md), the [architecture](docs/architecture.md) and the current stage in the [roadmap](docs/roadmap.md).

## Working with the owner

- Talk to the owner in Russian. Code, comments, documentation, commits and releases are in English.
- Bring important decisions to the owner instead of making them. **[P]** in the requirements marks a proposal, not a decision: ask before implementing it.
- When parts of a task are independent, give them to parallel agents with separate sets of files.

## Commits

- One feature or substantial change is one commit with a clear message. Do not commit intermediate steps.
- Push to `main` after the format check, build and tests pass locally, then check that CI passed.
- Tests and documentation go into the same commit as the behaviour they describe. Update `README.md` and `docs` as you work, and check that both still match the code before every commit. Record decisions in `docs/decisions.md`.
- The repository is public. Keep the owner's goals, profile, messages and statistics in `personal/`, which git ignores.

## Design

- The approved mockups are in [design](design/README.md). Look at the screen there before changing the interface.
- When a feature changes a window, change its mockup too: edit `design/src`, rebuild, update the canvas and commit the result.

## Engineering rules

- The agent does not poll when idle. Justify any new periodic timer in `docs/architecture.md`.
- Only the agent writes to the database.
- Rule logic lives in `Balancer.Core`, makes no Windows calls and is covered by tests.
- Automated tests never touch the real Steam client or its registry key.
- To check the agent with a real game, start it from an ordinary terminal. A process started by the Claude desktop app does not receive changes of the Steam registry key.

## Commands

```powershell
dotnet format --verify-no-changes
dotnet build
dotnet test
./build/publish-agent.ps1
```
