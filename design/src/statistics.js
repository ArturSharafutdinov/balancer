class Component extends DCLogic {
  constructor(props) {
    super(props);
    this.state = { month: props.period === 'Last month' };
    // Sample sessions. week 0 is the current one, matches the Overview window.
    const all = [
      { week: 0, day: 0, game: 'Hades II', m: 150, own: false }, { week: 0, day: 2, game: 'Factorio', m: 70, own: true },
      { week: 0, day: 2, game: 'Stardew Valley', m: 40, own: true }, { week: 0, day: 3, game: 'Stardew Valley', m: 35, own: true },
      { week: 0, day: 3, game: 'Hades II', m: 55, live: true },
      { week: 1, day: 1, game: 'Stardew Valley', m: 50, own: true }, { week: 1, day: 3, game: 'Hades II', m: 105, own: false },
      { week: 1, day: 5, game: 'Hades II', m: 85, own: true }, { week: 1, day: 6, game: 'Factorio', m: 180, own: false },
    ];
    let seed = 11;
    const random = () => (seed = (seed * 1103515245 + 12345) % 2147483648) / 2147483648;
    for (let week = 2; week < 24; week++) {
      const n = 4 + Math.floor(random() * 3), first = Math.floor(random() * 7);
      for (let i = 0; i < n; i++) {
        const r = random();
        all.push({ week, day: (first + i) % 7, game: r < 0.5 ? 'Hades II' : r < 0.8 ? 'Factorio' : 'Stardew Valley', m: 40 + 5 * Math.floor(random() * 16), own: random() < 0.78 - week * 0.018 });
      }
    }
    // ago: days before today, Thursday 14 January 2027
    this.all = all.map((s) => ({ ...s, ago: s.week * 7 + 3 - s.day }));
  }
  renderVals() {
    const { month } = this.state, NO = 'rgba(0,0,0,0)';
    const sum = (list) => list.reduce((n, s) => n + s.m, 0);
    const dur = (m) => (m >= 60 ? Math.floor(m / 60) + ' h' + (m % 60 ? ' ' + String(m % 60).padStart(2, '0') + ' min' : '') : m + ' min');
    const average = (list) => (list.length ? dur(Math.round(sum(list) / list.length)) : '');
    const share = (list) => { const done = list.filter((s) => !s.live); return { own: done.filter((s) => s.own).length, of: done.length }; };
    const words = (x) => (x.of ? x.own + ' of ' + x.of : '');
    const now = this.all.filter((s) => (month ? s.ago < 30 : s.week === 0)), before = this.all.filter((s) => (month ? s.ago >= 30 && s.ago < 60 : s.week === 1));
    const mine = share(now), earlier = 'Previous: ';

    const total = sum(now), big = [{ n: String(Math.floor(total / 60)), u: 'h' }];
    if (total % 60) big.push({ n: String(total % 60).padStart(2, '0'), u: 'min' });

    const date = (ago) => { const d = new Date(Date.UTC(2027, 0, 14 - ago)), part = (o) => d.toLocaleString('en', { ...o, timeZone: 'UTC' }); return { text: d.getUTCDate() + ' ' + part({ month: 'short' }), day: part({ weekday: 'short' }), monday: d.getUTCDay() === 1 }; };
    const buckets = month
      ? Array.from({ length: 30 }, (_, i) => { const ago = 29 - i, d = date(ago); return { name: ago === 0 ? 'Today' : d.monday && ago > 1 ? d.text : '', full: d.day + ', ' + d.text, list: now.filter((s) => s.ago === ago), current: ago === 0, pin: ago === 4 }; })
      : ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'].map((name, d) => ({ name, full: name, list: now.filter((s) => s.day === d), current: d === 3, future: d > 3 }));
    const columns = buckets.map((b, i) => {
      const value = b.list.length ? dur(sum(b.list)) : b.future ? '' : '0', edge = month ? (i < 3 ? 'left' : i > 26 ? 'right' : '') : '';
      return {
        name: b.name, value: month ? '' : value, date: b.full, time: b.list.length ? value : 'Not played', label: b.full + ': ' + (value || 'no data yet'),
        month, kind: month ? (b.pin ? 'col day pin' : 'col day') : 'col', width: month ? '24px' : '56px', radius: month ? '8px' : '12px', gap: month ? '3px' : '5px', inner: month ? '5px' : '7px',
        height: (Math.min(1, sum(b.list) / 180) * (month ? 122 : 118)).toFixed(1) + 'px',
        left: edge === 'left' ? '0' : edge ? 'auto' : '50%', right: edge === 'right' ? '0' : 'auto', shift: edge ? 'none' : 'translateX(-50%)',
        color: b.current ? '#ecefef' : '#a3adb1', weight: b.current ? 600 : 400,
      };
    });

    const games = [...new Set(now.map((s) => s.game))].map((name) => ({ name, list: now.filter((s) => s.game === name) }))
      .sort((a, b) => sum(b.list) - sum(a.list))
      .map((g) => ({ name: g.name, played: dur(sum(g.list)), count: g.list.length, average: average(g.list), own: words(share(g.list)) }));

    const choice = (text, on, pick) => ({ text, on, pick, bg: on ? '#333d42' : NO, color: on ? '#ecefef' : '#a3adb1' });
    return {
      __NAV__, big, caption: month ? 'played last month' : 'played this week', columns, games,
      periods: [choice('This week', !month, () => this.setState({ month: false })), choice('Last month', month, () => this.setState({ month: true }))],
      key: 'Full bar: 3 h daily limit',
      stats: [
        { name: 'Sessions', value: now.length, of: earlier + before.length, fill: '0%', track: NO },
        { name: 'Average session', value: average(now), of: earlier + average(before), fill: '0%', track: NO },
        { name: 'Ended by you', value: words(mine), of: earlier + words(share(before)), fill: (mine.own / mine.of * 100).toFixed(1) + '%', track: '#343d42' },
      ],
    };
  }
}
