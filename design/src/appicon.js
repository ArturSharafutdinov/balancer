class Component extends DCLogic {
  renderVals() {
    const full = '__FULL__', slate = '__SLATE__';
    return {
      files: ['Folder', 'File'], left: [1, 2, 3], right: [1, 2],
      themes: [
        { name: 'Windows, dark theme', icon: full, desk: '#27343b', bar: '#1c2226', ink: '#ffffff', blank: '#4a5960', active: '#323a3f', mark: '#9fb4bd' },
        { name: 'Windows, light theme', icon: slate, desk: '#c3d3da', bar: '#eef2f4', ink: '#14181a', blank: '#9fb0b8', active: '#ffffff', mark: '#4a5960' },
      ],
      sizes: [16, 24, 32, 48, 64, 128],
      groups: [{ name: 'Light emblem, dark theme', src: full, bg: '#1a1f22', ink: '#ecefef' }, { name: 'Dark emblem, light theme', src: slate, bg: '#eef2f4', ink: '#14181a' }],
    };
  }
}
