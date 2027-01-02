using Balancer.Core.Commands;
using Balancer.Data;

namespace Balancer.Agent.Enforcement;

/// <summary>Saves the messages that the user has changed. The interface shows them, the agent only writes them to the database.</summary>
internal sealed class MessageKeeper(MessageStore store)
{
    public AgentReply Execute(AgentRequest request)
    {
        if (request.Messages is not { } list)
        {
            return new AgentReply("The command is not complete.");
        }

        if (!list.IsValid(out string? problem))
        {
            return new AgentReply(problem);
        }

        store.Save(list);
        return new AgentReply();
    }
}
