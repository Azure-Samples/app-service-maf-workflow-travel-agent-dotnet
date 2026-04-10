using Azure.AI.Projects;
using Azure.AI.Projects.Agents;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelPlanner.Shared.Services;

namespace TravelPlanner.Shared.Agents;

public sealed record HostedAgentHandle(AIAgent Agent, string Name, string Version);

/// <summary>
/// Base implementation for Agent Framework agents
/// </summary>
public abstract class BaseAgent : IAgent
{
    protected readonly ILogger Logger;
    protected readonly AgentOptions Options;
    protected readonly AIProjectClient Client;

    public abstract string AgentType { get; }
    protected abstract string AgentName { get; }
    protected abstract string Instructions { get; }

    protected BaseAgent(
        ILogger logger,
        IOptions<AgentOptions> options)
    {
        Logger = logger;
        Options = options.Value;
        Client = new AIProjectClient(
            Options.AzureOpenAIEndpoint,
            new DefaultAzureCredential());
    }

    public virtual async Task<HostedAgentHandle> CreateAgentAsync(CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("Creating {AgentType} agent", AgentType);

        var agentVersionResult = await Client.Agents.CreateAgentVersionAsync(
            agentName: AgentType,
            options: new AgentVersionCreationOptions(new PromptAgentDefinition(model: Options.ModelDeploymentName)
            {
                Instructions = Instructions
            }),
            cancellationToken: cancellationToken);

        var agentVersion = agentVersionResult.Value;
        var agent = Client.AsAIAgent(agentVersion);

        Logger.LogInformation(
            "Created {AgentType} agent with name {AgentName}, version {AgentVersion}, and ID {AgentId}",
            AgentType,
            agentVersion.Name,
            agentVersion.Version,
            agentVersion.Id);

        return new HostedAgentHandle(agent, agentVersion.Name, agentVersion.Version);
    }

    public virtual async Task DeleteAgentAsync(HostedAgentHandle agentHandle, CancellationToken cancellationToken = default)
    {
        Logger.LogInformation(
            "Deleting {AgentType} agent {AgentName} version {AgentVersion}",
            AgentType,
            agentHandle.Name,
            agentHandle.Version);

        await Client.Agents.DeleteAgentVersionAsync(
            agentName: agentHandle.Name,
            agentVersion: agentHandle.Version,
            cancellationToken: cancellationToken);
    }
}
