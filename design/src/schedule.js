class Component extends DCLogic {
  constructor(props) {
    super(props);
    const plan = [0, 1, 2, 3, 4, 5, 6].map((d) => [{ id: 'w' + d, a: d < 5 ? 18.5 : 14, b: d < 5 ? 21.5 : 20 }]);
    const draft = plan.map((day) => day.map((w) => ({ ...w })));
    const changed = (props.scene ?? 'saved') === 'changed';
    if (changed) draft[4][0].b = 22.5;
    this.state = { saved: plan, draft, picked: changed ? 'w4' : null, typed: null, status: 'idle', gone: false };
    this.next = 1;
    this.move = (e) => this.onMove(e);
    this.up = () => { this.drag = null; };
  }
  START = 6; SPAN = 24; STEP = 0.25; MIN = 0.5;
  clock(t) { const m = Math.round(t * 60) % 1440; return String(Math.floor(m / 60)).padStart(2, '0') + ':' + String(m % 60).padStart(2, '0'); }
  parse(text, after) {
    const m = /^\s*(\d{1,2})[:.]?(\d{2})\s*$/.exec(text);
    if (!m || m[1] > 24 || m[2] > 59) return null;
    let t = Number(m[1]) % 24 + Number(m[2]) / 60;
    if (t < this.START || (after && t === this.START)) t += 24;
    return t;
  }
  room(day, a, b) {
    const before = day.filter((w) => w.b <= a + 1e-6).map((w) => w.b), later = day.filter((w) => w.a >= b - 1e-6).map((w) => w.a);
    return [Math.max(this.START, ...before), Math.min(this.START + this.SPAN, ...later)];
  }
  change(d, windows, picked) {
    const draft = this.state.draft.map((day, i) => (i === d ? windows : day));
    this.setState({ draft, picked, typed: null, status: 'idle' });
  }
  time(e, rect) { return this.START + (e.clientX - rect.left) / rect.width * this.SPAN; }
  onDown(d, e) {
    if (e.button) return;
    const box = e.currentTarget, rect = box.getBoundingClientRect(), t = this.time(e, rect), edge = 12 / rect.width * this.SPAN;
    const day = this.state.draft[d], hit = day.find((w) => t >= w.a && t <= w.b);
    try { box.setPointerCapture(e.pointerId); } catch {}
    if (hit) {
      const others = day.filter((w) => w !== hit), [lo, hi] = this.room(others, hit.a, hit.b);
      this.drag = { d, rect, t, others, lo, hi, id: hit.id, a: hit.a, b: hit.b, mode: t - hit.a < edge ? 'from' : hit.b - t < edge ? 'to' : 'whole' };
      this.setState({ picked: hit.id, typed: null });
    } else {
      const at = Math.round(t / this.STEP) * this.STEP, [lo, hi] = this.room(day, at, at);
      this.drag = { d, rect, t, others: day, lo, hi, id: 'n' + this.next++, a: at, b: at, mode: 'new' };
      this.setState({ picked: null, typed: null });
    }
  }
  onMove(e) {
    const g = this.drag;
    if (!g) return;
    const snap = (x) => Math.round(x / this.STEP) * this.STEP, clamp = (x, lo, hi) => Math.min(hi, Math.max(lo, x));
    const t = this.time(e, g.rect), by = snap(t - g.t);
    let { a, b } = g;
    if (g.mode === 'from') a = clamp(a + by, g.lo, b - this.MIN);
    else if (g.mode === 'to') b = clamp(b + by, a + this.MIN, g.hi);
    else if (g.mode === 'whole') { const s = clamp(by, g.lo - a, g.hi - b); a += s; b += s; }
    else {
      if (Math.abs(t - g.t) < this.STEP / 2 || g.hi - g.lo < this.MIN) return;
      const p = clamp(snap(t), g.lo, g.hi);
      if (p >= g.a) { b = clamp(Math.max(p, a + this.MIN), g.lo, g.hi); a = Math.min(a, b - this.MIN); }
      else { a = clamp(Math.min(p, b - this.MIN), g.lo, g.hi); b = Math.max(b, a + this.MIN); }
    }
    const was = this.state.draft[g.d].find((w) => w.id === g.id);
    if (was && was.a === a && was.b === b) return;
    this.change(g.d, [...g.others, { id: g.id, a, b }].sort((x, y) => x.a - y.a), g.id);
  }
  renderVals() {
    const { saved, draft, picked, typed, status, gone } = this.state;
    const none = gone && draft.every((day) => !day.length);
    const names = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'], TODAY = 3;
    const pos = (t) => ((t - this.START) / this.SPAN * 100).toFixed(3) + '%';
    const dur = (m) => (m >= 60 ? Math.floor(m / 60) + ' h' + (m % 60 ? ' ' + String(m % 60).padStart(2, '0') + ' min' : '') : m + ' min');
    const remove = (d, id) => this.change(d, draft[d].filter((w) => w.id !== id), null);

    const days = draft.map((day, d) => ({
      name: names[d].slice(0, 3) + (d === TODAY ? ', today' : ''), color: d === TODAY ? '#ecefef' : '#a3adb1', weight: d === TODAY ? 600 : 400,
      down: (e) => this.onDown(d, e),
      windows: day.map((w) => ({
        left: pos(w.a), width: ((w.b - w.a) / this.SPAN * 100).toFixed(3) + '%', on: w.id === picked,
        text: w.b - w.a >= (w.id === picked ? 2.5 : 2) ? this.clock(w.a) + ' – ' + this.clock(w.b) : '',
        label: names[d] + ', ' + this.clock(w.a) + ' to ' + this.clock(w.b),
        bg: '#40371f', line: w.id === picked ? '#e3b94f' : '#40371f', grip: w.id === picked ? '#e3b94f' : 'rgba(0,0,0,0)',
        pick: () => { if (this.state.picked !== w.id) this.setState({ picked: w.id, typed: null }); },
        key: (e) => { if (e.key === 'Delete') remove(d, w.id); },
      })),
    }));

    const d = draft.findIndex((day) => day.some((w) => w.id === picked)), cur = d < 0 ? null : draft[d].find((w) => w.id === picked);
    const commit = () => {
      if (!this.state.typed || !cur) return;
      const a = this.parse(typed.from), b = this.parse(typed.to, true), [lo, hi] = this.room(draft[d].filter((w) => w !== cur), cur.a, cur.b);
      if (a === null || b === null || b - a < this.MIN || a < lo || b > hi) this.setState({ typed: null });
      else this.change(d, draft[d].map((w) => (w === cur ? { ...w, a, b } : w)).sort((x, y) => x.a - y.a), cur.id);
    };
    const shown = typed ?? (cur && { from: this.clock(cur.a), to: this.clock(cur.b) });
    const pick = cur && {
      day: names[d], from: shown.from, to: shown.to, commit,
      typeFrom: (e) => this.setState({ typed: { ...shown, from: e.target.value } }),
      typeTo: (e) => this.setState({ typed: { ...shown, to: e.target.value } }),
      enter: (e) => { if (e.key === 'Enter') commit(); }, remove: () => remove(d, cur.id),
    };

    let more = 0, less = 0;
    const touched = new Set();
    for (let i = 0; i < 7; i++) for (let t = this.START; t < this.START + this.SPAN; t += 1 / 60) {
      const has = (p) => p[i].some((w) => t + 0.005 >= w.a && t + 0.005 < w.b), was = has(saved), now = has(draft);
      if (now && !was) more++;
      if (was && !now) less++;
      if (now !== was) touched.add(names[i]);
    }
    const on = touched.size === 1 ? ' on ' + [...touched][0] : ' on ' + touched.size + ' days';
    const undo = () => this.setState({ draft: saved, picked: null, typed: null, status: 'idle', gone: false });
    const clear = () => this.setState({ draft: draft.map(() => []), picked: null, typed: null, status: 'idle', gone: true });
    const save = () => this.setState(more || none ? { status: 'waiting', picked: null } : { status: 'done', saved: draft, picked: null });
    const bar = status === 'waiting' ? { title: 'Starts tomorrow at 20:20', note: 'Old schedule applies until then', undo, undoText: 'Cancel change', save: null }
      : status === 'done' ? { title: 'Saved', note: 'New schedule is in effect', undo: null, save: null }
      : more || less ? {
        title: none ? 'Schedule removed' : [more && '+' + dur(more), less && '−' + dur(less)].filter(Boolean).join(', ') + on,
        note: more || none ? 'Starts 24 hours after saving' : 'Starts right after saving', undo, undoText: 'Undo', save,
      } : null;

    return {
      __NAV__, clear: none ? null : clear,
      about: none ? 'Without schedule, games run at any time. Drag to add hours.' : draft.some((day) => day.length) ? 'Games run only during these hours. Drag to add or resize.' : 'Schedule is empty, games are always blocked. Drag to add hours.',
      days, pick, picked: !!cur, bar, move: this.move, up: this.up,
      hours: [6, 9, 12, 15, 18, 21, 24, 27, 30].map((t) => ({ left: pos(t), text: this.clock(t), line: t > 6 && t < 30 ? '#1f262a' : NONE })),
    };
  }
}
