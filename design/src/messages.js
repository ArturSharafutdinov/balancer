class Component extends DCLogic {
  constructor(props) {
    super(props);
    const m = (set, why, instead, on = true) => ({ set, why, instead, on });
    const all = [
      m('hours', 'You set this schedule with a clear head. Trust it.', 'Go for a ten-minute walk.'),
      m('hours', 'Games will still be here at 18:30.', 'Pick one task for today and start it.'),
      m('hours', 'Cravings fade within minutes.', 'Drink some water and open a window.'),
      m('hours', 'Playing now takes time from your evening.', 'Read ten pages of your book.', false),
      m('hours', 'Games won\'t help when you\'re tired.', 'Lie down for ten minutes, no phone.'),
      m('limit', 'Enough for today, just as planned.', 'Stretch for five minutes.'),
      m('limit', 'Stopping on time makes tomorrow easier.', 'Pack your bag for tomorrow.'),
      m('end', 'Session over, right on schedule.', 'Turn off your monitor and stand up.'),
    ].map((x, id) => ({ ...x, id }));
    this.state = { all, set: 'hours', open: props.scene === 'editing' ? 1 : null, importing: props.scene === 'import', done: null, back: null };
    this.next = all.length;
  }
  // stands in for the file the person would pick; the format is the one shown on screen
  file = `Evenings are short. Keep this one for your plans.
Cook something new.

You wanted to play less. Start now.
Call an old friend.

Boredom isn't a reason to play.
Tidy one shelf.`;
  read(text) {
    const { all, set } = this.state, key = (m) => m.why + '|' + m.instead, known = new Set(all.filter((m) => m.set === set).map(key));
    const fresh = text.split(/\r?\n\s*\r?\n/).map((part) => part.split(/\r?\n/).map((t) => t.trim()).filter(Boolean)).filter((p) => p.length)
      .map(([why, instead = '']) => ({ set, why, instead, on: true })).filter((m) => !known.has(key(m)) && known.add(key(m)));
    const count = fresh.length === 1 ? '1 message' : fresh.length + ' messages';
    this.setState({ all: [...fresh.map((m) => ({ ...m, id: this.next++ })), ...all], importing: false, open: null, back: fresh.length ? all : null, done: fresh.length ? count + ' added' : 'No new messages in file' });
  }
  renderVals() {
    const { all, set, open, importing, done, back } = this.state, rest = { done: null, back: null };
    const change = (id, part) => this.setState({ all: this.state.all.map((m) => (m.id === id ? { ...m, ...part } : m)), ...rest });
    const about = { hours: 'Shown at game launch', limit: 'Shown at game launch', end: 'Shown after games are closed' };
    const tab = (id, text) => ({ text, on: id === set, pick: () => this.setState({ set: id, open: null, ...rest }), bg: id === set ? '#333d42' : NONE, color: id === set ? '#ecefef' : '#a3adb1' });
    return {
      __NAV__, when: done ?? (all.some((m) => m.set === set && m.on) ? about[set] : 'No active messages, window appears without them'), whenInk: done ? '#ecefef' : '#a3adb1', importing,
      target: { hours: 'Outside schedule', limit: 'Limit reached', end: 'Time\'s up' }[set],
      startImport: () => this.setState({ importing: true, open: null, ...rest }), cancelImport: () => this.setState({ importing: false }), choose: () => this.read(this.file),
      undo: back ? () => this.setState({ all: back, ...rest }) : null,
      sets: [tab('hours', 'Outside schedule'), tab('limit', 'Limit reached'), tab('end', 'Time\'s up')],
      add: () => { const id = this.next++; this.setState({ all: [{ set, why: '', instead: '', on: true, id }, ...all], open: id, importing: false, ...rest }); },
      list: all.filter((m) => m.set === set).map((m) => ({
        why: m.why, instead: m.instead, on: m.on, ink: m.on ? '#ecefef' : '#a3adb1', editing: m.id === open, closed: m.id !== open,
        track: m.on ? '#e3b94f' : '#59656b', knob: m.on ? '24px' : '4px', dot: m.on ? '#14181a' : '#ecefef',
        open: () => this.setState({ open: m.id, importing: false }), close: () => this.setState({ open: null, all: all.filter((x) => x.why.trim() || x.instead.trim()) }),
        toggle: () => change(m.id, { on: !m.on }), remove: () => this.setState({ open: null, all: all.filter((x) => x.id !== m.id), ...(m.why.trim() ? { done: 'Message deleted', back: all } : rest) }),
        setWhy: (e) => change(m.id, { why: e.target.value }), setInstead: (e) => change(m.id, { instead: e.target.value }),
      })),
    };
  }
}
