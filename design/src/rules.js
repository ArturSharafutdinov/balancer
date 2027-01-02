class Component extends DCLogic {
  constructor(props) {
    super(props);
    const saved = {
      day: 180, week: 720, hasDay: true, hasWeek: true, warn: 10, count: 1, per: 'week', len: 30,
      apps: [{ name: 'Steam and its games', path: 'Can\'t be removed', fixed: true }, { name: 'EpicGamesLauncher.exe', path: 'C:\\Program Files\\Epic Games\\Launcher' }, { name: 'Minecraft.exe', path: 'C:\\Games\\Minecraft' }],
    };
    this.state = { saved, draft: props.scene === 'changed' ? { ...saved, day: 210 } : saved, status: 'idle' };
  }
  renderVals() {
    const { saved, draft, status } = this.state;
    const dur = (m) => (m >= 60 ? Math.floor(m / 60) + ' h' + (m % 60 ? ' ' + String(m % 60).padStart(2, '0') + ' min' : '') : m + ' min');
    const set = (part) => this.setState({ draft: { ...draft, ...part }, status: 'idle' });
    const step = (label, key, by, min, max, show, width) => ({
      step: true, label, value: show(draft[key]), width, atMin: draft[key] <= min, atMax: draft[key] >= max,
      less: () => set({ [key]: Math.max(min, draft[key] - by) }), more: () => set({ [key]: Math.min(max, draft[key] + by) }),
    });
    const toggle = (label, key) => ({
      toggle: () => set({ [key]: !draft[key] }), label, gap: '8px', on: draft[key], track: draft[key] ? '#e3b94f' : '#59656b', knob: draft[key] ? '24px' : '4px', dot: draft[key] ? '#14181a' : '#ecefef',
    });
    const limit = (label, key, has, by, max) => {
      const control = step(label, key, by, by, max, (m) => (draft[has] ? dur(m) : 'No limit'), '92px');
      return [toggle(label, has), draft[has] ? control : { ...control, atMin: true, atMax: true }];
    };
    const amount = (r, key, has) => (r[has] ? dur(r[key]) : 'no limit'), value = (r, key, has) => (r[has] ? r[key] : Infinity);
    const per = (value, text) => ({ text, on: draft.per === value, pick: () => set({ per: value }), bg: draft.per === value ? '#333d42' : NONE, color: draft.per === value ? '#ecefef' : '#a3adb1' });
    const times = (n) => (n === 0 ? 'None' : String(n));
    const rows = [
      { name: 'Daily limit', note: 'Resets at 06:00', controls: limit('Daily limit', 'day', 'hasDay', 15, 720) },
      { name: 'Weekly limit', note: 'Resets on Monday', controls: limit('Weekly limit', 'week', 'hasWeek', 30, 5040) },
      { name: 'Warning', note: 'Before time runs out', controls: [step('Warning', 'warn', 5, 5, 30, (m) => m + ' min', '92px')] },
      { name: 'Extensions', note: 'Extra time for running games', controls: [
        step('How many', 'count', 1, 0, 5, times, '64px'),
        ...(draft.count ? [{ label: 'How often', seg: [per('day', 'Per day'), per('week', 'Per week')] }, step('How long', 'len', 5, 5, 60, (m) => m + ' min', '92px')] : []),
      ] },
    ];

    const extra = (r) => r.count * r.len * (r.per === 'day' ? 7 : 1);
    const names = (r) => r.apps.map((a) => a.name);
    const added = names(draft).filter((n) => !names(saved).includes(n)), removed = names(saved).filter((n) => !names(draft).includes(n));
    const changes = [];
    const note = (text, loose) => changes.push({ text, loose });
    for (const [name, key, has] of [['Daily limit', 'day', 'hasDay'], ['Weekly limit', 'week', 'hasWeek']]) {
      const was = value(saved, key, has), now = value(draft, key, has);
      if (was !== now) note(name + ': ' + amount(saved, key, has) + ' → ' + amount(draft, key, has), now > was);
    }
    if (draft.warn !== saved.warn) note('Warning: ' + saved.warn + ' min → ' + draft.warn + ' min', false);
    if (draft.count !== saved.count || draft.per !== saved.per || draft.len !== saved.len) note(draft.count ? 'Extensions: ' + times(draft.count) + ' per ' + draft.per + ', ' + draft.len + ' min' : 'No extensions', extra(draft) > extra(saved));
    for (const n of added) note(n + ' added', false);
    for (const n of removed) note(n + ' removed', true);
    const loose = changes.some((c) => c.loose), strict = changes.some((c) => !c.loose);

    const undo = () => this.setState({ draft: saved, status: 'idle' });
    const save = () => this.setState(loose ? { status: 'waiting' } : { status: 'done', saved: draft });
    const bar = status === 'waiting' ? { title: 'Starts tomorrow at 20:20', note: 'Old rules apply until then', undo, undoText: 'Cancel change', save: null }
      : status === 'done' ? { title: 'Saved', note: 'New rules are in effect', undo: null, save: null }
      : changes.length ? {
        title: changes.length === 1 ? changes[0].text : changes.length + ' changes',
        note: loose ? (strict ? 'All changes start' : changes.length > 1 ? 'Start' : 'Starts') + ' 24 hours after saving' : changes.length > 1 ? 'Start right after saving' : 'Starts right after saving',
        undo, undoText: 'Undo', save,
      } : null;
    return {
      __NAV__, rows, bar,
      apps: draft.apps.map((a) => ({ name: a.name, path: a.path, label: 'Remove ' + a.name, remove: a.fixed ? null : () => set({ apps: draft.apps.filter((x) => x !== a) }) })),
      add: () => { if (!names(draft).includes('Battle.net.exe')) set({ apps: [...draft.apps, { name: 'Battle.net.exe', path: 'C:\\Program Files (x86)\\Battle.net' }] }); },
    };
  }
}
