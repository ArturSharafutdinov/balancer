class Component extends DCLogic {
  constructor(props) {
    super(props);
    this.state = { shown: true };
  }
  renderVals() {
    const at = (h, m = 0) => h + m / 60, game = (text, a, b) => ({ text, a, b });
    const s = {
      schedule: { from: 17.5, to: 22, now: at(17, 50), date: '14 Jan 2027', cause: 'Steam closed, outside schedule', why: 'You set this schedule with a clear head. Trust it.', instead: 'Go for a ten-minute walk.',
        open: [18.5, 21.5], openText: '18:30 – 21:30', games: [], unlocks: 'Steam unlocks 18:30', rest: '3 h left today' },
      limit: { from: 13.5, to: 20.5, now: at(17, 50), date: '16 Jan 2027', cause: 'Steam closed, daily limit reached', why: 'Enough for today, just as planned.', instead: 'Stretch for five minutes.',
        open: [14, 17.5], openText: '', blocked: 'Blocked', games: [game('Factorio', at(14, 10), at(15, 40)), game('Hades II', 16, 17.5)], unlocks: 'Steam unlocks tomorrow 14:00', rest: 'Played today 3 h' },
      end: { from: 18.25, to: 21.75, now: 21.5, date: '14 Jan 2027', cause: 'Steam closed, time\'s up', why: 'Session over, right on schedule.', instead: 'Turn off your monitor and stand up.',
        open: [18.5, 21.5], openText: '', games: [game('Stardew Valley', at(18, 40), at(19, 15)), game('Hades II', at(19, 25), 21.5)], unlocks: 'Steam unlocks tomorrow 18:30', rest: 'Played today 2 h 40 min' },
    }[this.props.scene ?? 'schedule'];
    const pct = (x) => (x / (s.to - s.from) * 100).toFixed(3) + '%', pos = (t) => pct(t - s.from);
    const clock = (t) => { const m = Math.round(t * 60); return Math.floor(m / 60) + ':' + String(m % 60).padStart(2, '0'); };
    const zone = (a, b, text, bg, color, inside) => ({ left: pos(a), width: pct(b - a), text, bg, color, radius: inside ? '7px' : '12px', top: inside ? '24px' : '20px', height: inside ? '28px' : '36px', pad: inside ? '6px' : '12px' });
    const tens = [], first = Math.ceil(s.from * 6 - 1e-6), last = Math.floor(s.to * 6 + 1e-6);
    for (let i = first; i <= last; i++) tens.push(i);
    const { shown } = this.state;
    return {
      shown, hidden: !shown, hide: () => this.setState({ shown: false }), show: () => this.setState({ shown: true }),
      cause: s.cause, why: s.why, instead: s.instead, unlocks: s.unlocks, rest: s.rest, date: s.date, clock: clock(s.now), blanks: [1, 2, 3, 4],
      now: pos(s.now), nowText: 'Now ' + clock(s.now),
      label: 'Now ' + clock(s.now) + '. ' + s.unlocks + '. ' + s.games.map((g) => g.text + ' ' + clock(g.a) + ' to ' + clock(g.b)).join(', '),
      zones: [zone(s.open[0], s.open[1], s.openText, '#40371f', '#ecefef'), ...s.games.map((g) => zone(g.a, g.b, g.text, '#e3b94f', '#14181a', true)), ...(s.blocked ? [zone(s.now, s.to, s.blocked, 'rgba(0,0,0,0)', '#a3adb1')] : [])],
      ticks: tens.map((i) => ({ left: pos(i / 6), height: i % 6 ? '6px' : '16px', color: i % 6 ? '#59656b' : '#a3adb1' })),
      hours: tens.filter((i) => i % 6 === 0).map((i) => ({ left: pos(i / 6), text: clock(i / 6), shift: i / 6 === s.to ? 'translateX(-100%)' : 'translateX(-50%)' })),
    };
  }
}
