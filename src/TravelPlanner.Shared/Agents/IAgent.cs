namespace TravelPlanner.Shared.Agents;

/// <summary>
/// Base interface for all Agent Framework agents
/// </summary>
public interface IAgent
{
    /// <summary>
    /// The unique identifier for this agent type
    /// </summary>
    string AgentType { get; }

    /// <summary>
    /// Creates a Foundry-backed agent instance for the current operation
    /// </summary>
    Task<HostedAgentHandle> CreateAgentAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Cleans up any hosted agent resources created for the operation
    /// </summary>
    Task DeleteAgentAsync(HostedAgentHandle agentHandle, CancellationToken cancellationToken = default);
}
