# Requirements

Markers: **[A]** means approved by the project owner, **[P]** means a proposal that awaits a decision.

## 1. What gets blocked

- **[A]** All of Steam: the client, the store, chat and every game. As a consequence, Steam does not download updates during blocked hours.
- **[A]** Any `.exe` the user has added manually.
- **[A]** Games from the `steamapps\common` folder that are started without Steam.

## 2. When playing is allowed

Playing is allowed when both conditions are true:

1. **[A]** the current time is within the schedule;
2. **[A]** the overall limit is not used up.

**The schedule [A]** is set in the interface: any number of intervals for each day of the week. An interval can cross midnight. Until a schedule is set, the time of day is not limited. An empty schedule blocks every hour.

**The limit [A]** is set in the interface, separately for the day and for the week.
- **[A]** Each of the two limits can be turned off.
- **[A]** Time counts while a game is running, not while Steam is open.
- **[A]** For the daily limit, a new day starts at 06:00, so that midnight does not grant a new limit in the middle of a session. The time can be changed in the settings.
- **[A]** The week starts on Monday, at the same time as the day.

**[A]** Until rules are set, the app blocks nothing and only collects statistics.

## 3. Trying to play during blocked time

1. **[A]** Steam or the game is closed.
2. **[A]** A window with a motivational message appears: why it is better not to play now, and what to do instead.
3. **[A]** The window also shows when the next allowed time starts and how much of the limit is left. It also shows a timeline of the day.
4. **[A]** The attempt is recorded in the statistics.
5. **[A]** If Steam started by itself at Windows sign-in, it is closed without a window and does not count as an attempt. On first launch, the app offers to turn off Steam autostart. The offer stays on the Overview page until the user answers it and is made only once.

## 4. When allowed time ends

A session ends at whichever comes first: the end of the interval, the end of the daily limit or the end of the weekly limit.

1. **[A]** A warning appears 10 minutes before the end (the time is configurable). If the game is started with less time than that remaining, the warning appears immediately.
2. **[A]** When time is up, the game is closed automatically.
   - **[A]** The game is first asked to close normally; after 30 seconds its process is terminated.
   - **[A]** Then all of Steam is closed, even if only the limit has run out and the scheduled hours are still in progress.

- **[A]** The warning never takes focus away from the game, neither when it appears nor when its buttons are clicked. The game is not minimized, and key presses do not end up in the app's window.
- **[A]** The warning shows the time left, one short line, “Quit before time runs out.”, and two buttons: extend the session and hide the card. The extend button is highlighted. There are no hotkeys.
- **[A]** The warning is a small card in the top right corner. The line is always the same and does not come from the message sets. The card stays until the user hides it or time runs out. When no extensions are left, only the hide button is shown.
- **[A]** After time runs out, a window like the one in section 3 shows a message from the end-of-session set.

## 5. Extending a session

- **[A]** The user sets the number of extensions, the period and the duration in the interface. Example: once a week for 30 minutes.
- **[A]** Only a session that is already running can be extended. A game cannot be started during blocked time, and there is no emergency access.
- **[A]** An extension is activated with a button in the warning window.
- **[A]** An extension works whatever the reason for the session ending, including the limit. The minutes played count towards the statistics and the limit.
- **[A]** Unused extensions do not carry over to the next period.

## 6. Changing the rules

- **[A]** Making the rules stricter takes effect immediately.
- **[A]** Loosening the rules takes effect after 24 hours.
- **[A]** A pending loosening can be cancelled before it takes effect.
- **[A]** If one saved change both loosens and tightens the rules, the whole change takes effect after 24 hours.
- **[A]** Loosening means any newly allowed minute, a higher limit, more extensions or removing an `.exe` from the list. Extensions are compared by the time they can add in one day and in one week.
- **[A]** Three settings that could be used to get around the rules also wait 24 hours: turning off autostart, moving the start of the day and restoring a backup with looser rules. Turning autostart on takes effect immediately.
- **[A]** The initial setup takes effect immediately, separately for the Schedule, Rules and Settings pages. The first saved change of a page does not wait even if it loosens the rules. This works for 24 hours after the very first rules were saved. Later, every loosening waits, even on a page that was never used. Going back to the initial values does not bring this back. The schedule needs no such exception: the first one is always stricter than none.
- **[A]** The schedule can be removed completely, which allows playing at any time again. This loosens the rules, so it takes effect after 24 hours.
- **[A]** If there are unsaved changes, the app asks before its window closes: save, do not save or stay.
- **[A]** Balancer itself and programs from the Windows folder cannot be added to the blocked programs. Steam cannot be added either, because it is always on the list.

## 7. Messages

- **[A]** The message pack is written by AI, based on the user's goals, studies, hobbies and interests.
- **[A]** A message consists of a reason and a specific activity that can be started within a couple of minutes.
- **[A]** Messages can be imported from a file as well as added by hand.
- **[A]** The file is plain text with two lines for each message, the reason and the activity, and an empty line between messages. Imported messages are added to the open set. Existing messages stay, and repeated ones are skipped.
- **[A]** There are separate sets for different situations: launch outside the schedule, limit reached, end of session.
- **[A]** Messages can be edited, disabled and added in the interface. The open set can be exported to the same kind of file.
- Implemented without a separate decision: every language has its own messages, a reason and an activity have at most 200 characters each, and if all messages of a set are off, the block window appears without one.
- **[A]** Recent messages are not repeated.
- **[P]** A pack with all the sets is a plain JSON file that can be imported and exported. Other users get a neutral pack and a prompt template that any AI can use to write a personal one.
- **[P]** The owner's personal pack is not stored in git.

## 8. Statistics

**[A]** Required:

- time per game, number of sessions, average session;
- **share of sessions the user ended on their own**: the main measure of the ability to stop. It is the number of sessions with the end reason `User` divided by all sessions except `Unknown`;
- a launch shorter than a minute does not count as a session. Its time still counts as time played;
- attractive charts. The first version has one chart, time played per day, for this week or the last 30 days. Pointing at a day shows its date and time played.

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
| Overview | Time left today or until games unlock, time played today and this week, extensions left, a timeline of the day, recent sessions |
| Statistics | The chart from section 8, a table of games, this week or the last 30 days |
| Schedule | A weekly grid where intervals are drawn with the mouse |
| Rules | Limits, warning, extensions, the `.exe` list |
| Settings | Autostart, start of the day, messages (viewing, editing, import and export), backup, CSV export, theme, language |

- **[A]** The interface is available in English and Russian. The language is chosen in Settings and changes at once. More languages can be added later by translating one resource file.
- **[A]** Settings can save a backup: one file with the schedule, rules, messages and statistics. The app asks before it restores one.
  - Rules and messages are replaced. Looser rules wait 24 hours, as section 6 says.
  - Statistics are not replaced: only missing sessions, extensions and attempts are added. Otherwise an old backup would give back time that has already been played.
- **[A]** Settings can export all sessions as CSV: game, start, end, minutes played, who or what ended the session. Launches shorter than a minute are left out.
- **[P]** On first launch the app uses the Windows language if it is supported, and English otherwise.
- **[P]** Light and dark themes.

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

**[A]** Balancer is installed from one ordinary `.exe` file and needs nothing else, including .NET.

- **[P]** It is installed for the current user without administrator rights, starts with Windows, and can be updated by running a newer installer.
- **[P]** Uninstalling asks whether to delete the statistics and settings, and keeps them by default.

## 11. Ideas for later

- **Weekly review.** A short summary and one question: what to change next week.
- **Time converted into goals.** "You played 4 hours less than last week. That is two study sessions."
- **Importing past playtime** from Steam, so that the statistics do not start from zero.
- **Other launchers:** Epic, GOG, Battle.net.
- **Writing messages with AI inside the app,** strictly opt-in and with the user's own API key.
