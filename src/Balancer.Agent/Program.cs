using Balancer.Agent;

return args switch
{
    [] => BackgroundAgent.Run(),
    ["--stop"] => BackgroundAgent.Stop(),
    ["--probe"] => Probe.RunInConsole(),
    _ => 2,
};
