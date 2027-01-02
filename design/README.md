# Interface design

Mockups of every Balancer window. The sources are here, so the design can be changed together with the app. All data in the mockups is made up.

## Folders

| Folder | Contents |
|---|---|
| `src` | Sources. `window.html` is the main window with the Overview page, `pages.mjs` holds Rules, Settings and Messages, and every other screen has an `.html` file with its layout and a `.js` file with its data and behaviour |
| `logo` | Logo and emblem |
| `canvas` | Built files of the design canvas on claude.ai. Do not edit them by hand |
| `screens` | Pictures of all screens. The same script makes larger pictures for the [website](../site/README.md) |
| `preview` | Canvas runtime for the local preview. It is not in the repository |

## Changing the design

1. Edit the files in `src`. A new screen also needs a line in `build.mjs`, in the `Screens` and `Canvas` parts.
2. Build the canvas and update the pictures. This needs Node.js 20.11 or newer and Microsoft Edge:

   ```powershell
   node design/screenshots.mjs
   ```

3. To click through the screens, start the preview and open http://127.0.0.1:47811/Main.dc.html:

   ```powershell
   node design/build.mjs --serve
   ```

4. Publish the files from `canvas` to the design canvas, and commit the sources, the canvas and the pictures together.

The pictures and the preview need `preview/support.js`. On a new computer, save `artifact-type/dc-runtime.js` from the design canvas under this name. `node design/build.mjs` works without it.

## Screens

| | |
|---|---|
| **1. Playing now**<br>![Playing now](screens/01-playing-now.png) | **2. Before games unlock**<br>![Before games unlock](screens/02-before-games-unlock.png) |
| **3. First launch**<br>![First launch](screens/03-first-launch.png) | **4. Schedule**<br>![Schedule](screens/04-schedule.png) |
| **5. Schedule, unsaved change**<br>![Schedule, unsaved change](screens/05-schedule-unsaved-change.png) | **6. Statistics, this week**<br>![Statistics, this week](screens/06-statistics-this-week.png) |
| **7. Statistics, last month**<br>![Statistics, last month](screens/07-statistics-last-month.png) | **8. Rules**<br>![Rules](screens/08-rules.png) |
| **9. Rules, unsaved change**<br>![Rules, unsaved change](screens/09-rules-unsaved-change.png) | **10. Settings**<br>![Settings](screens/10-settings.png) |
| **11. Settings, unsaved change**<br>![Settings, unsaved change](screens/11-settings-unsaved-change.png) | **12. Messages**<br>![Messages](screens/12-messages.png) |
| **13. Messages, import**<br>![Messages, import](screens/13-messages-import.png) | **14. Warning**<br>![Warning](screens/14-warning.png) |
| **15. Warning, extended**<br>![Warning, extended](screens/15-warning-extended.png) | **16. Blocked, outside schedule**<br>![Blocked, outside schedule](screens/16-blocked-outside-schedule.png) |
| **17. Blocked, daily limit**<br>![Blocked, daily limit](screens/17-blocked-daily-limit.png) | **18. Time's up**<br>![Time's up](screens/18-times-up.png) |
| **19. App icon in Windows**<br>![App icon in Windows](screens/19-app-icon-in-windows.png) | **20. Closing with unsaved changes**<br>![Closing with unsaved changes](screens/20-closing-with-unsaved-changes.png) |
| **21. Restoring backup**<br>![Restoring backup](screens/21-restoring-backup.png) | |
