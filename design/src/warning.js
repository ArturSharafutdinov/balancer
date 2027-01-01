class Component extends DCLogic {
  constructor(props) {
    super(props);
    this.state = { mode: props.scene ?? 'warning', shown: true };
  }
  renderVals() {
    const { mode, shown } = this.state, extended = mode === 'extended';
    return {
      shown, hidden: !shown, show: () => this.setState({ shown: true, mode: this.props.scene ?? 'warning' }), hide: () => this.setState({ shown: false }),
      left: extended ? '40' : '10',
      extend: mode === 'warning' ? () => this.setState({ mode: 'extended' }) : null,
    };
  }
}
