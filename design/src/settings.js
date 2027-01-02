class Component extends DCLogic {
  constructor(props) {
    super(props);
    const saved = { auto: true, start: 6 };
    this.state = { saved, draft: props.scene === 'changed' ? { ...saved, auto: false } : saved, status: 'idle', lang: 'English', langOpen: false };
  }
  renderVals() {
    const { saved, draft, status } = this.state, { auto, start } = draft;
    const set = (part) => this.setState({ draft: { ...draft, ...part }, status: 'idle' });
    const clock = (h) => String(h).padStart(2, '0') + ':00';
    const off = saved.auto && !auto, on = !saved.auto && auto, moved = start !== saved.start;
    const changes = [off && 'Start with Windows: off', on && 'Start with Windows: on', moved && 'Day start: ' + clock(saved.start) + ' → ' + clock(start)].filter(Boolean);
    const late = off || moved;
    const undo = () => this.setState({ draft: saved, status: 'idle' });
    const save = () => this.setState(late ? { status: 'waiting' } : { status: 'done', saved: draft });
    const bar = status === 'waiting' ? { title: 'Starts tomorrow at 20:20', note: 'Old settings apply until then', undo, undoText: 'Cancel change', save: null }
      : status === 'done' ? { title: 'Saved', note: 'New settings are in effect', undo: null, save: null }
      : changes.length ? { title: changes.length === 1 ? changes[0] : changes.length + ' changes', note: late ? (on ? 'All changes start' : changes.length > 1 ? 'Start' : 'Starts') + ' 24 hours after saving' : 'Starts right after saving', undo, undoText: 'Undo', save } : null;
    return {
      __NAV__, bar,
      rows: [
        { name: 'Start with Windows', note: 'Needed to block games', controls: [{ label: 'Start with Windows', gap: '0', on: auto, toggle: () => set({ auto: !auto }), track: auto ? '#e3b94f' : '#59656b', knob: auto ? '24px' : '4px', dot: auto ? '#14181a' : '#ecefef' }] },
        { name: 'Day starts at', note: 'Daily limit resets at this time', controls: [{ step: true, label: 'Day starts at', value: clock(start), width: '64px', atMin: start <= 0, atMax: start >= 12, less: () => set({ start: Math.max(0, start - 1) }), more: () => set({ start: Math.min(12, start + 1) }) }] },
        { name: 'Language', note: 'Changes at once', controls: [{ menu: () => this.setState({ langOpen: !this.state.langOpen }), label: 'Language', value: this.state.lang, expanded: this.state.langOpen, options: ['English', 'Русский'].map((text) => ({ text, on: text === this.state.lang, bg: text === this.state.lang ? '#333d42' : NONE, pick: () => this.setState({ lang: text, langOpen: false }) })) }] },
        { name: 'Messages', note: 'Shown when games are blocked or time runs out', controls: [{ href: 'Messages.dc.html', text: 'Open' }] },
        { name: 'Backup', note: 'Schedule, rules, messages and statistics in one file', controls: [{ button: 'Restore' }, { button: 'Back up' }] },
        { name: 'Export statistics', note: 'All sessions as CSV', controls: [{ button: 'Export' }] },
      ],
    };
  }
}
