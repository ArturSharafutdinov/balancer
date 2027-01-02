# Roadmap

Each stage ends with something that is already usable or that removes a risk.

Tests and CI/CD are part of every stage: new behaviour comes with tests, and the pipelines are kept up to date.

## Stage 0. Tracking prototype

A console program that prints Steam and game events. It does not close anything.

- [x] Install the .NET SDK and C++ Build Tools
- [x] Solution, tests, CI and release pipelines
- [x] Detect Steam, its games and the foreground game
- [x] Answer questions 1 and 5 from the [risk list](architecture.md#risks-and-what-to-check-in-the-prototype)
- [ ] Answer question 2 and the rest of question 3

**Done when** starting and closing a real game is detected without polling, and idle CPU usage is 0%.

## Stage 1. Time tracking

- [x] `Core`: session models
- [x] `Agent`: sessions, SQLite, crash recovery
- [x] One installer with everything inside, autostart
- [x] Tests: midnight, sleep, clock changes

**Done when** the agent has run unattended for a week and its times match Steam to within a couple of minutes.

## Stage 2. Rules and blocking

- [x] `Core`: schedule, limits, extensions, delayed loosening, all with tests
- [x] `Agent`: warning, closing the game and Steam, named pipe
- [x] Block and warning windows with real data
- [x] Neutral messages in English and Russian
- [ ] Personal message pack

**Done when** all scenarios from sections 3–6 of the [requirements](requirements.md) work with a real game.

## Stage 3. Interface

- [x] [Screen mockups](../design/README.md)
- [x] App shell, English and Russian with a switch in Settings
- [x] Schedule and rules, with the rule settings in Settings
- [x] Messages
- [x] Overview and statistics
- [x] Backup and export of statistics
- [x] Offer to turn off Steam autostart
- [ ] Light and dark themes
- [ ] README with screenshots of the finished app

**Done when** everything can be configured without editing files.

## Stage 4. Protection against impulsive bypassing

- [ ] A Windows service that restarts the agent and stores the rules
- [ ] Reaction to clock changes
- [ ] Uninstalling the app with the same 24-hour delay

To be done only if stages 1–3 turn out not to be enough.

## Stage 5. Publication

- [x] License: MIT
- [ ] Icon
- [ ] Check trademarks for the name Balancer
- [ ] Neutral message packs, first-run wizard
- [ ] Code signing, updates

## Stage 6. Website

- [x] [Landing page](../site/README.md) in English
- [ ] Approval by the owner
- [ ] Hosting
- [ ] Download button and pictures of the real app, after the first release
