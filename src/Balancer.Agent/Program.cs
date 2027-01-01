using Balancer.Agent;

return args switch
{
    [] => new BackgroundAgent(AgentSettings.Default).Run(),
    ["--stop"] => new BackgroundAgent(AgentSettings.Default).Stop(),
    ["--probe"] => Probe.RunInConsole(AgentSettings.Default),
    _ => 2,
};
