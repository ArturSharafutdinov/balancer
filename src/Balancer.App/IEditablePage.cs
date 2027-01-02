namespace Balancer.App;

/// <summary>A page with changes that can be unsaved when the window closes.</summary>
public interface IEditablePage
{
    /// <summary>The name of the page.</summary>
    string Name { get; }

    bool HasChanges { get; }

    /// <summary>A command was sent, and the agent has not answered yet.</summary>
    bool IsBusy { get; }

    /// <summary>Ends when the agent has answered the last command.</summary>
    Task LastCommand { get; }

    Task SaveAsync();
}
