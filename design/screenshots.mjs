// Builds the canvas and saves a picture of every screen to design/screens: node design/screenshots.mjs
import { execFile } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { promisify } from 'node:util';
import { serve } from './build.mjs';

const run = promisify(execFile);
const root = import.meta.dirname;
const edge = path.join(process.env['ProgramFiles(x86)'], 'Microsoft', 'Edge', 'Application', 'msedge.exe');
const { boards } = JSON.parse(fs.readFileSync(path.join(root, 'canvas', 'canvas.json'), 'utf8'));
const screens = path.join(root, 'screens');
const profiles = fs.mkdtempSync(path.join(os.tmpdir(), 'balancer-design-'));
const server = await serve();

fs.rmSync(screens, { recursive: true, force: true });
fs.mkdirSync(screens);

const queue = Object.entries(boards);
async function worker(id) {
  for (let next = queue.shift(); next; next = queue.shift()) {
    const [file, board] = next;
    // "9. Rules, unsaved change" -> "09-rules-unsaved-change.png"
    const [number, ...words] = board.title.toLowerCase().replaceAll("'", '').split(/[^a-z0-9]+/);
    const picture = path.join(screens, [number.padStart(2, '0'), ...words].join('-') + '.png');
    await run(edge, [
      '--headless', '--disable-gpu', '--hide-scrollbars', '--no-first-run', '--force-device-scale-factor=1',
      '--user-data-dir=' + path.join(profiles, String(id)), `--window-size=${board.w},${board.h}`,
      '--virtual-time-budget=3000', '--screenshot=' + picture, `http://127.0.0.1:${server.address().port}/${file}`,
    ], { timeout: 30_000 });
    if (!fs.existsSync(picture)) throw new Error('No picture of ' + file);
  }
}
try {
  await Promise.all([1, 2, 3, 4].map(worker));
} finally {
  server.close();
  fs.rmSync(profiles, { recursive: true, force: true, maxRetries: 10, retryDelay: 200 });
}
console.log(fs.readdirSync(screens).length + ' pictures in design/screens');
