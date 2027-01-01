# Requirements

Markers: **[A]** means approved by the project owner, **[P]** means a proposal that awaits a decision.

## 1. What gets blocked

- **[A]** All of Steam: the client, the store, chat and every game. As a consequence, Steam does not download updates during blocked hours.
- **[A]** Any `.exe` the user has added manually.
- **[P]** Games from the `steamapps\common` folder that are started without Steam.

## 2. When playing is allowed

Playing is allowed when both conditions are true:

1. **[A]** the current time is within the schedule;
2. **[A]** the overall limit is not used up.

**The schedule [A]** is set in the interface: any number of intervals for each day of the week. An interval can cross midnight.

**The limit [A]** is set in the interface, separately for the day and for the week.
- **[P]** Each of the two limits can be turned off.
- **[P]** Time counts while a game is running, not while Steam is open.
- **[P]** The week starts on Monday. For the daily limit, a new day starts at 05:00 (configurable), so that midnight does not grant a new limit in the middle of a session.

**[P]** Until rules are set, the app blocks nothing and only collects statistics.

## 3. Trying to play during blocked time

1. **[A]** Steam or the game is closed.
2. **[A]** A window with a motivational message appears: why it is better not to play now, and what to do instead.
3. **[P]** The window also shows when the next allowed time starts and how much of the limit is left.
4. **[P]** The attempt is recorded in the statistics.
5. **[P]** If Steam started by itself at Windows sign-in, it is closed without a window and does not count as an attempt. On first launch, the app offers to turn off Steam autostart.

## 4. When allowed time ends

A session ends at whichever comes first: the end of the interval, the end of the daily limit or the end of the weekly limit.

1. **[A]** A warning appears 10 minutes before the end (the time is configurable). If the game is started with less time than that remaining, the warning appears immediately.
2. **[A]** When time is up, the game is closed automatically.
   - **[P]** The game is first asked to close normally; after 30 seconds its process is terminated.
   - **[A]** Then all of Steam is closed, even if only the limit has run out and the scheduled hours are still in progress.

The warning must not take focus away from the game: key presses must not end up in the app's window.

## 5. Extending a session

- **[A]** The user sets the number of extensions, the period and the duration in the interface. Example: once a week for 30 minutes.
- **[A]** Only a session that is already running can be extended. A game cannot be started during blocked time, and there is no emergency access.
- **[P]** An extension is activated from the warning window.
- **[P]** An extension works whatever the reason for the session ending, including the limit. The minutes played count towards the statistics and the limit.
- **[P]** Unused extensions do not carry over to the next period.

## 6. Changing the rules

- **[A]** Making the rules stricter takes effect immediately.
- **[A]** Loosening the rules takes effect after 24 hours.
- **[P]** A pending loosening can be cancelled before it takes effect.
- **[P]** Loosening means any newly allowed minute, a higher limit, more extensions or removing an `.exe` from the list. If a change is mixed, the whole change is delayed.
- **[P]** The initial setup takes effect immediately.

## 7. Messages

- **[A]** The message pack is written by AI, based on the user's goals, studies, hobbies and interests.
- **[P]** A message consists of a reason and a specific activity that can be started within a couple of minutes.
- **[P]** There are separate sets for different situations: launch outside the schedule, limit reached, warning, end of session.
- **[P]** Recent messages are not repeated. Messages can be edited, disabled and added in the interface.
- **[P]** A pack is a plain JSON file that can be imported and exported. Other users get a neutral pack and a prompt template that any AI can use to write a personal one.
- **[P]** The owner's personal pack is not stored in git.

## 8. Statistics

**[A]** Required:

- time per game, number of sessions, average session;
- **share of sessions the user ended on their own**: the main measure of the ability to stop. It is the number of sessions with the end reason `user` divided by all sessions except `crash_or_unknown`;
- attractive charts.

**[P]** Additional:

| Metric | Purpose |
|---|---|
| Attempts to play during blocked time | Shows whether the impulse is weakening |
| Extensions used | How realistic the rules are |
| "Day of week × hour" heat map | When most of the playing happens |
| Trends by day, week and month | The overall direction |
| Longest and median session | Short launches distort the average |
| Actual time and limit for the week | How much is left |
| Time with the game in the foreground | Tells playing apart from a minimized window |

## 9. Interface

A separate program that is opened a few times a week. **[A]** Requirements: a convenient and attractive UI, charts, and all settings inside the app.

| Section | Contents |
|---|---|
| Overview | Time left today and this week, the next allowed window, upcoming rule changes |
| Statistics | Charts from section 8, a page for each game, a period filter |
| Schedule | A weekly grid where intervals are drawn with the mouse |
| Rules | Limits, warning, extensions, the `.exe` list |
| Messages | Viewing, editing, import and export |
| Settings | Theme, language, autostart, backup, CSV export |

**[P]** Light and dark themes, English and Russian UI.

## 10. Non-functional requirements

These are targets and still have to be measured on the prototype.

| Metric | Target |
|---|---|
| Agent CPU usage when idle | 0%, no periodic wake-ups |
| Agent memory | 15 MB at most |
| Window after a launch attempt | within 2 seconds |
| Data lost on power failure | at most 5 minutes of the current session |
| Network | not used |

The app does not inject itself into game processes or read their memory, so that it does not conflict with anti-cheat software.

## 11. Ideas for later

- **Weekly review.** A short summary and one question: what to change next week.
- **Time converted into goals.** "You played 4 hours less than last week. That is two study sessions."
- **Importing past playtime** from Steam, so that the statistics do not start from zero.
- **Other launchers:** Epic, GOG, Battle.net.
- **Writing messages with AI inside the app,** strictly opt-in and with the user's own API key.
