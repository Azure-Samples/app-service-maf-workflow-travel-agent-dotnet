using Azure.AI.Projects;
using Azure.AI.Projects.Agents;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Foundry;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelPlanner.Shared.Services;

namespace TravelPlanner.Shared.Agents;

public sealed record HostedAgentHandle(AIAgent Agent, string Name, string? Version = null);

/// <summary>
/// Base implementation for Agent Framework agents
/// </summary>
public abstract class BaseAgent : IAgent
{
    protected readonly ILogger Logger;
    protected readonly AgentOptions Options;
    protected readonly AIProjectClient Client;
    protected readonly AgentAdministrationClient AgentAdministrationClient;

    public abstract string AgentType { get; }
    protected abstract string AgentName { get; }
    protected abstract string Instructions { get; }

    protected BaseAgent(
        ILogger logger,
        IOptions<AgentOptions> options)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(options);

        Logger = logger;
        Options = options.Value;

        if (Options.AzureOpenAIEndpoint is null)
        {
            throw new InvalidOperationException("Agent:AzureOpenAIEndpoint must be configured with a Foundry project endpoint.");
        }

        if (string.IsNullOrWhiteSpace(Options.ModelDeploymentName))
        {
            throw new InvalidOperationException("Agent:ModelDeploymentName must be configured.");
        }

        var credential = new DefaultAzureCredential();

        Client = new AIProjectClient(
            Options.AzureOpenAIEndpoint,
            credential);
        AgentAdministrationClient = new AgentAdministrationClient(
            Options.AzureOpenAIEndpoint,
            credential);
    }

    public virtual async Task<HostedAgentHandle> CreateAgentAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Logger.LogInformation(
            "Creating hosted {AgentType} Foundry agent with model {ModelDeploymentName}",
            AgentType,
            Options.ModelDeploymentName);

        var agentVersionResult = await AgentAdministrationClient.CreateAgentVersionAsync(
            agentName: AgentType,
            options: new ProjectsAgentVersionCreationOptions(
                new DeclarativeAgentDefinition(model: Options.ModelDeploymentName)
                {
                    Instructions = Instructions
                }),
            cancellationToken: cancellationToken);

        var agentVersion = agentVersionResult.Value;
        var agent = Client.AsAIAgent(agentVersion);

        Logger.LogInformation(
            "Created hosted {AgentType} agent with name {AgentName}, version {AgentVersion}, and ID {AgentId}",
            AgentType,
            agentVersion.Name,
            agentVersion.Version,
            agentVersion.Id);

        return new HostedAgentHandle(agent, agentVersion.Name, agentVersion.Version);
    }

    protected async Task<string> RunPromptAsync(
        string prompt,
        string fallbackResponse,
        CancellationToken cancellationToken = default)
    {
        var agentHandle = await CreateAgentAsync(cancellationToken);

        try
        {
            var response = await agentHandle.Agent.RunAsync(
                prompt,
                cancellationToken: cancellationToken);

            return string.IsNullOrWhiteSpace(response.Text)
                ? fallbackResponse
                : response.Text;
        }
        finally
        {
            try
            {
                await DeleteAgentAsync(agentHandle, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.LogWarning(
                    ex,
                    "Failed to clean up {AgentType} agent {AgentName}",
                    AgentType,
                    agentHandle.Name);
            }
        }
    }

    public virtual async Task DeleteAgentAsync(HostedAgentHandle agentHandle, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(agentHandle.Version))
        {
            Logger.LogDebug(
                "No hosted Foundry cleanup required for {AgentType} agent {AgentName}",
                AgentType,
                agentHandle.Name);
            return;
        }

        Logger.LogInformation(
            "Deleting {AgentType} agent {AgentName} version {AgentVersion}",
            AgentType,
            agentHandle.Name,
            agentHandle.Version);

        await AgentAdministrationClient.DeleteAgentVersionAsync(
            agentName: agentHandle.Name,
            agentVersion: agentHandle.Version,
            cancellationToken: cancellationToken);
    }
}
