// Builds the design canvas from the sources in src: node design/build.mjs
// With --serve it also opens a local preview: node design/build.mjs --serve
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import { rules, settings, messages } from './src/pages.mjs';

const root = import.meta.dirname;
const read = (file) => fs.readFileSync(path.join(root, file), 'utf8').replaceAll('\r\n', '\n');
const write = (file, text) => fs.writeFileSync(path.join(root, 'canvas', file), text);

/** Replaces text that must occur exactly once, so a changed source breaks the build and not the result. */
function once(text, from, to) {
  const count = text.split(from).length - 1;
  if (count !== 1) throw new Error(count + ' matches: ' + from.slice(0, 90));
  return text.replace(from, () => to);
}

const WINDOW_TITLE = '<title>Overview while a game is running</title>';
const PREVIEW = '"$preview":{"width":1200,"height":660}';
const DARK_SQUARE = '<rect width="623" height="623" fill="#0D0E13"/>';

// ---- Logo and emblem ----

// The window is always dark, so the wordmark colour does not follow the system theme.
const logoShapes = read('logo/balancer-logo.svg')
  .replace(/<title.*?<\/title>\s*/s, '')
  .replace(/<style>.*?<\/style>\s*/s, '')
  .replace(/<!--.*?-->\s*/gs, '')
  .replace('class="wordmark" fill="#101318"', 'fill="#FEF3DF"')
  .replace(DARK_SQUARE, '')
  .replace(/<(path|rect)([^>]*?)\/>/gs, '<$1$2></$1>')
  .trim();
const logo = (height) => logoShapes.replace(/<svg[^>]*>/,
  `<svg width="${(451 * height / 110).toFixed(1)}" height="${height}" viewBox="0 0 451 110" role="img" aria-label="Balancer">`);

const emblem = once(read('logo/balancer-windows.svg'), DARK_SQUARE, '');
const darkEmblem = once(emblem, '#FEF3DF', '#1F3A44').replace('#DBAB50', '#A8741A');
const dataUri = (svg) => 'data:image/svg+xml;base64,' + Buffer.from(svg).toString('base64');

// ---- Window shared by all screens ----

let base = read('src/window.html');
{
  const start = base.indexOf('<div style="width: 80px; flex: none; display: flex; justify-content: center"><svg');
  const last = 'color: #a3adb1">Balancer</div>';
  const end = base.indexOf(last, start) + last.length;
  if (start < 0 || end < start) throw new Error('title bar');
  base = base.slice(0, start) + '<div style="flex: 1; display: flex; padding-left: 26px">' + logo(28) + '</div>' + base.slice(end);
}
{
  // Menu entries that have a screen become links.
  const start = base.indexOf('<button type="button" class="nav"');
  const end = base.indexOf('</button>', start) + 9;
  const button = base.slice(start, end);
  const inner = button.slice(button.indexOf('>') + 1, -9);
  const style = /style="([^"]*)"/.exec(button)[1];
  base = base.slice(0, start)
    + `<sc-if value="{{ n.href }}" hint-placeholder-val="{{ true }}"><a class="nav" href="{{ n.href }}" aria-current="{{ n.current }}" style="${style}">${inner}</a></sc-if>\n`
    + `<sc-if value="{{ n.plain }}" hint-placeholder-val="{{ false }}"><button type="button" class="nav" aria-current="{{ n.current }}" style="${style}">${inner}</button></sc-if>`
    + base.slice(end);
}
base=once(base,'.bl .nav:hover{background:#1f262a}','.bl .nav:hover{background:#1f262a}\n.bl a.nav{text-decoration:none}\n.bl a.nav:focus-visible{outline:2px solid #ecefef;outline-offset:-2px}\n.bl .quiet:hover{background:#333c41}\n.bl .act:hover{background:#262d31!important}\n.bl .seg:hover{color:#ecefef}\n.bl .step:hover{background:#262d31!important;color:#ecefef!important}\n.bl .step:disabled{opacity:.35;pointer-events:none}\n.bl .open{color:#ecefef;text-decoration:none}\n.bl .crumb:hover{color:#ecefef!important}\n.bl .msg:hover span:first-child{color:#f0cd72!important}\n.bl .undo:hover{color:#f0cd72!important}\n.bl main a:focus-visible{outline:2px solid #ecefef;outline-offset:2px}\n.bl .tip{opacity:0}\n.bl .pin .tip,.bl .day:hover .tip{opacity:1}\n.bl .days:hover .day:not(:hover) .tip{opacity:0}\n.bl .day:hover .bar,.bl .days:not(:hover) .pin .bar{background:#2b3439!important}\n.bl .win:hover{filter:brightness(1.15)}\n.bl input:focus-visible{outline:2px solid #ecefef;outline-offset:0}');

const navStart = base.indexOf('    const icons = {');
const navEnd = base.indexOf('    }));', navStart) + 8;
/** The code of the menu with the given entry selected. */
const nav = (name) => base.slice(navStart, navEnd)
  .replaceAll('i === 0', `label === '${name}'`)
  .replace('label, icon: icons[label],', "label, icon: icons[label], href: links[label] ?? '', plain: !links[label],")
  .replace('.map((label, i) =>', '.map((label) =>')
  .replace('    const nav =', "    const links = { Overview: 'Main.dc.html', Statistics: 'Statistics.dc.html', Schedule: 'Schedule.dc.html', Rules: 'Rules.dc.html', Settings: 'Settings.dc.html' };\n    const nav =");

const contentStart = base.indexOf('>', base.indexOf('<main ')) + 1;
const contentEnd = base.indexOf('</main>');
const scriptStart = base.indexOf('<script type="text/x-dc"');
const windowStart = base.indexOf('<div class="bl"');
const afterWindow = base.slice(contentEnd, scriptStart).replace(/^<\/main>\s*<\/div>\s*<\/div>/, '');

const property = (name, options, initial = options[0]) => `"${name}":{"editor":"enum","options":${JSON.stringify(options)},"default":"${initial}"},`;
const script = (properties, code) => `<script type="text/x-dc" data-dc-script data-props='{${properties}${PREVIEW}}'>\n${code}</script>\n</body>\n</html>\n`;
const titled = (html, title) => once(html, WINDOW_TITLE, `<title>${title}</title>`);

/** A page of the main window. */
function page(file, title, html, properties, section = title) {
  const code = read(`src/${file}.js`)
    .replace('  renderVals() {\n', () => "  renderVals() {\n    const NONE = 'rgba(0,0,0,0)';\n" + nav(section).replaceAll(' : NO', ' : NONE') + '\n')
    .replace('__NAV__', 'nav');
  return titled(base.slice(0, contentStart) + '\n' + html + base.slice(contentEnd, scriptStart) + script(properties, code), title);
}

/** Anything that is not inside the main window. */
const standalone = (file, title, properties, fill = (text) => text) =>
  titled(base.slice(0, windowStart) + fill(read(`src/${file}.html`)) + afterWindow + script(properties, fill(read(`src/${file}.js`))), title);

/** Another state of an existing screen. */
const scene = (title, screen) => once(once(read('src/scene.html'), '__TITLE__', title), '__SCREEN__', screen);

// ---- Screens ----

fs.mkdirSync(path.join(root, 'canvas'), { recursive: true });
const changed = property('scene', ['saved', 'changed']);
const popup = (text) => text.replace('__EMBLEM__', dataUri(emblem)).replace('__LOGO28__', () => logo(24));

write('Main.dc.html', base.slice(0, navStart) + nav('Overview') + base.slice(navEnd));
write('Closed.dc.html', scene('Overview before games unlock', 'name="Main" scene="closed"'));
write('Empty.dc.html', scene('Overview on first launch', 'name="Main" scene="empty"'));
write('Schedule.dc.html', page('schedule', 'Schedule', read('src/schedule.html'), changed));
write('ScheduleChange.dc.html', scene('Schedule, unsaved change', 'name="Schedule" scene="changed"'));
write('Statistics.dc.html', page('statistics', 'Statistics', read('src/statistics.html'), property('period', ['This week', 'Last month'])));
write('StatisticsMonth.dc.html', scene('Statistics for the last month', 'name="Statistics" period="Last month"'));
write('Rules.dc.html', page('rules', 'Rules', rules, changed));
write('RulesChange.dc.html', scene('Rules, unsaved change', 'name="Rules" scene="changed"'));
write('Settings.dc.html', page('settings', 'Settings', settings, changed));
write('SettingsChange.dc.html', scene('Settings, unsaved change', 'name="Settings" scene="changed"'));
write('Messages.dc.html', page('messages', 'Messages', messages, property('scene', ['list', 'editing', 'import'], 'editing'), 'Settings'));
write('MessagesImport.dc.html', scene('Messages, import', 'name="Messages" scene="import"'));
write('Warning.dc.html', standalone('warning', 'Warning', property('scene', ['warning', 'extended', 'none']), popup));
write('WarningExtended.dc.html', scene('Warning, extended', 'name="Warning" scene="extended"'));
write('Block.dc.html', standalone('block', 'Blocked, outside schedule', property('scene', ['schedule', 'limit', 'end']), popup));
write('BlockLimit.dc.html', scene('Blocked, daily limit', 'name="Block" scene="limit"'));
write('BlockEnd.dc.html', scene('Time is up', 'name="Block" scene="end"'));
write('Unsaved.dc.html', standalone('unsaved', 'Closing with unsaved changes', '', popup));
write('Restore.dc.html', standalone('restore', 'Restoring a backup', '', popup));
write('AppIcon.dc.html', standalone('appicon', 'App icon in Windows', '',
  (text) => text.replace('__FULL__', dataUri(emblem)).replace('__SLATE__', dataUri(darkEmblem))));

// ---- Canvas: one row of boards per section ----

const sections = [
  ['heading', 'Overview', { Main: 'Playing now', Closed: 'Before games unlock', Empty: 'First launch' }],
  ['schedule', 'Schedule', { Schedule: 'Schedule', ScheduleChange: 'Schedule, unsaved change' }],
  ['statistics', 'Statistics', { Statistics: 'Statistics, this week', StatisticsMonth: 'Statistics, last month' }],
  ['rules', 'Rules', { Rules: 'Rules', RulesChange: 'Rules, unsaved change' }],
  ['settings', 'Settings', { Settings: 'Settings', SettingsChange: 'Settings, unsaved change', Messages: 'Messages', MessagesImport: 'Messages, import' }],
  ['warning', 'Warning', { Warning: 'Warning', WarningExtended: 'Warning, extended' }],
  ['block', 'Blocked', { Block: 'Blocked, outside schedule', BlockLimit: 'Blocked, daily limit', BlockEnd: "Time's up" }],
  ['icon', 'App icon', { AppIcon: 'App icon in Windows' }],
  ['unsaved', 'Closing', { Unsaved: 'Closing with unsaved changes' }],
  ['restore', 'Backup', { Restore: 'Restoring backup' }],
];
const boards = {}, notes = {};
let number = 0;
sections.forEach(([id, heading, screens], row) => {
  const y = row * 1060;
  notes[id] = { x: 0, y: y - 300, text: heading, kind: 'title1', maxW: 2480 };
  Object.entries(screens).forEach(([file, title], column) => {
    boards[file + '.dc.html'] = {
      x: column * 1280, y, w: 1200, h: 660, title: ++number + '. ' + title, radius: 8,
      ...(file === 'AppIcon' ? {} : { is_interactive: true }),
    };
  });
});
write('canvas.json', JSON.stringify({
  v: 3, createdOnFiles: { v: 1, at: '2027-01-01T13:30:00Z' }, title: 'Balancer: app window', launch: { view: 'canvas' },
  pages: [], boards, notes, order: Object.keys(boards), designSystems: [],
}) + '\n');
console.log(number + ' screens in design/canvas');

// ---- Preview ----

/** Serves the built screens and the canvas runtime, which is not part of the repository. */
export function serve(port = 0) {
  if (!fs.existsSync(path.join(root, 'preview', 'support.js'))) {
    throw new Error('design/preview/support.js is missing, see design/README.md');
  }
  const server = http.createServer((request, response) => {
    const name = path.basename(new URL(request.url, 'http://localhost').pathname);
    const file = path.join(root, name === 'support.js' ? 'preview' : 'canvas', name);
    if (!name || !fs.existsSync(file)) return response.writeHead(404).end();
    response.writeHead(200, { 'content-type': name.endsWith('.js') ? 'text/javascript' : 'text/html; charset=utf-8', 'cache-control': 'no-store' });
    response.end(fs.readFileSync(file));
  });
  return new Promise((resolve) => server.listen(port, '127.0.0.1', () => resolve(server)));
}

if (process.argv.includes('--serve')) {
  await serve(47811);
  console.log('http://127.0.0.1:47811/Main.dc.html');
}
