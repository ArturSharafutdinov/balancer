// The evening on the first screen. Minutes are counted from 17:30.
const byId = (id) => document.getElementById(id);
const hero = document.querySelector('.hero');
const clock = byId('clock');
const START = 60; // 18:30
const END = 240; // 21:30
const WARNING = 10;
const EXTENSION = 30;
let extended = false;
let hidden = false;

// Colors of the scene at several moments. Values between them are mixed.
const names = ['--top', '--horizon', '--sun', '--far', '--mid', '--near', '--tree'];
const sky = [
  [0, '#1f5560', '#7fb3b4', '#fff0c4', '#3d7077', '#336469', '#25494f', '#1a3a41'],
  [130, '#2a5360', '#c9b283', '#ffe7a6', '#527074', '#3f6167', '#27484f', '#193239'],
  [230, '#2a3a49', '#d98f4e', '#ffd98a', '#80655a', '#4f4b4d', '#263a41', '#18282f'],
  [262, '#16222e', '#3d4a58', '#e8c98a', '#2f3e4a', '#25343e', '#1a2b33', '#12212a'],
  [300, '#0a131b', '#1f3441', '#e8c98a', '#1f313c', '#192a34', '#14252d', '#0e1b22'],
];
const channels = (color) => [1, 3, 5].map((i) => parseInt(color.slice(i, i + 2), 16));
const mix = (a, b, part) => {
  const to = channels(b);
  return `rgb(${channels(a).map((value, i) => Math.round(value + (to[i] - value) * part)).join(' ')})`;
};
const time = (minutes) => {
  const total = 17 * 60 + 30 + minutes;
  return `${Math.floor(total / 60)}:${String(total % 60).padStart(2, '0')}`;
};

function paint(now) {
  const next = Math.max(1, sky.findIndex(([minute]) => minute >= now));
  const [from, to] = [sky[next - 1], sky[next]];
  const part = (now - from[0]) / (to[0] - from[0]);
  names.forEach((name, i) => hero.style.setProperty(name, mix(from[i + 1], to[i + 1], part)));
  hero.style.setProperty('--sun-x', `${60 - (now / 230) ** 3 * 10}%`);
  hero.style.setProperty('--sun-y', `${20 + (now / 230) ** 2 * 44}%`);
  hero.style.setProperty('--stars', Math.max(0, Math.min(0.9, (now - 220) / 60)));
  hero.style.setProperty('--lamp', now > 200 ? '#ffcf70' : '#1a3a41');
}

function show(id, text) {
  byId(id).hidden = !text;
  if (text) byId(id).textContent = text;
}

function update() {
  const now = Number(clock.value);
  const end = END + (extended ? EXTENSION : 0);
  const left = end - now;
  const closed = now < START || left <= 0;
  const warned = !closed && (left <= WARNING || (extended && now < END));
  paint(now);
  hero.style.setProperty('--now', `${now / 3}%`);
  hero.style.setProperty('--end', `${end / 3}%`);

  document.querySelector('.left').hidden = closed;
  byId('buttons').hidden = closed;
  byId('extend').hidden = extended;
  let status;
  if (now < START) {
    status = 'Steam closes at once. A note opens instead.';
    show('why', 'Steam closed, outside schedule');
    show('main', 'You set this schedule with a clear head. Trust it.');
    show('gold', 'Go for a ten-minute walk.');
    show('next', `Steam unlocks ${time(START)}`);
  } else if (closed) {
    status = 'Game closes, then Steam. The evening is yours.';
    show('why', "Time's up");
    show('main', 'Session over, right on schedule.');
    show('gold', 'Turn off your monitor and stand up.');
    show('next', 'Steam unlocks tomorrow 18:30');
  } else {
    byId('left').textContent = left;
    show('why');
    show('main');
    show('next');
    show('gold', 'Quit before time runs out.');
    if (!warned) status = 'You play. Nothing pops up.';
    else if (left <= WARNING) status = `${left} min to finish and save.`;
    else status = `Extended until ${time(end)}. No extensions left.`;
  }
  byId('card').classList.toggle('off', (!closed && !warned) || (hidden && !closed));
  byId('status').replaceChildren(Object.assign(document.createElement('b'), { textContent: time(now) }), ` ${status}`);
  clock.setAttribute('aria-valuetext', `${time(now)}. ${status}`);
}

// On load the evening moves to the warning once, then waits for the reader.
let frame = 0;
const stop = () => cancelAnimationFrame(frame);
if (matchMedia('(prefers-reduced-motion: no-preference)').matches) {
  const from = 120;
  const to = END - WARNING;
  let begin;
  clock.value = from;
  const step = (moment) => {
    begin ??= moment;
    const part = Math.min(1, (moment - begin) / 3200);
    clock.value = Math.round(from + (to - from) * (1 - (1 - part) ** 3));
    update();
    if (part < 1) frame = requestAnimationFrame(step);
  };
  frame = requestAnimationFrame(step);
}
update();

clock.addEventListener('pointerdown', stop);
clock.addEventListener('keydown', stop);
clock.addEventListener('input', () => {
  hidden = false;
  if (Number(clock.value) < START) extended = false;
  update();
});
byId('extend').addEventListener('click', () => {
  stop();
  extended = true;
  update();
  byId('hide').focus({ preventScroll: true });
});
byId('hide').addEventListener('click', () => {
  stop();
  hidden = true;
  update();
  clock.focus({ preventScroll: true });
});

// Notes from src/Balancer.App/Messages/en/OutsideSchedule.txt
const notes = [
  ['Cravings fade within minutes.', 'Drink some water and open a window.'],
  ['Games will still be here later.', 'Pick one task for today and start it.'],
  ["Boredom isn't a reason to play.", 'Tidy one shelf.'],
  ['Playing now takes time from your evening.', 'Read ten pages of a book.'],
  ['You set this schedule with a clear head. Trust it.', 'Go for a ten-minute walk.'],
];
let note = 0;
byId('another').hidden = false;
byId('another').addEventListener('click', () => {
  note = (note + 1) % notes.length;
  [...byId('note').children].forEach((line, i) => { line.textContent = notes[note][i]; });
});
