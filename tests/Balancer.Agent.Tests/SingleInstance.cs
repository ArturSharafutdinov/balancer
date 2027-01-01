namespace Balancer.Agent.Tests;

/// <summary>Tests that use parts of the agent of which a process can have only one. They run one after another.</summary>
[CollectionDefinition(Name)]
public sealed class SingleInstance
{
    public const string Name = "Single instance";
}
