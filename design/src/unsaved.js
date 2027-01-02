class Component extends DCLogic {
  constructor(props) {
    super(props);
    this.state = { shown: true };
  }
  renderVals() {
    const { shown } = this.state;
    return { shown, hidden: !shown, hide: () => this.setState({ shown: false }), show: () => this.setState({ shown: true }) };
  }
}
