# Website

The landing page of Balancer. It is plain HTML, CSS and JavaScript without a build step and without requests to other sites. It is not hosted anywhere yet.

Open `index.html` in a browser to see it.

The first screen is one evening. The slider moves the time from 17:30 to 22:30 and shows what the app does at each moment: closes Steam, stays out of the way, warns, ends the session. The page ends with the next morning.

## Keep it true

- The page says only what the app does or what the approved design shows. Plans are listed under **In progress**. When a feature is finished, move it to **Works now**.
- Numbers come from measurements in the [architecture](../docs/architecture.md#tracking).
- Notes in `script.js` repeat `src/Balancer.App/Messages/en/OutsideSchedule.txt`, and the window on the first screen repeats the texts of the app.
- Pictures in `img` are made from the mockups by `node design/screenshots.mjs`. Replace them with pictures of the real app when its windows are finished.
- `img/emblem.svg` is a copy of `src/Balancer.App/Assets/emblem-light.svg`.

## When the first installer is released

Change both **Follow on GitHub** buttons to a download link, and update the line under the first button, the text above the last one and the section **Where it stands**.
