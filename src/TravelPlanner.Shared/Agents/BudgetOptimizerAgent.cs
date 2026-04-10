using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelPlanner.Shared.Models;
using TravelPlanner.Shared.Services;

namespace TravelPlanner.Shared.Agents;

/// <summary>
/// Optimizes budget allocation and provides cost estimates
/// </summary>
public class BudgetOptimizerAgent : BaseAgent
{
    public override string AgentType => "BudgetOptimizer";
    protected override string AgentName => "Budget Optimization Specialist";

    protected override string Instructions => "You are a travel budget optimization expert. Allocate budgets across accommodation, food, activities, and transport. Provide realistic cost estimates, suggest cost-saving strategies, identify low-cost alternatives, and always include an emergency fund.";

    public BudgetOptimizerAgent(
        ILogger<BudgetOptimizerAgent> logger,
        IOptions<AgentOptions> options)
        : base(logger, options)
    {
    }

    public Task<BudgetBreakdown> OptimizeBudgetAsync(
        decimal totalBudget,
        int days,
        string destination,
        string travelStyle,
        string itinerarySummary,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Logger.LogInformation(
            "Calculating structured budget breakdown for {Destination} using {TravelStyle} profile",
            destination,
            travelStyle);

        // The workflow currently consumes the structured allocation only. Keep the
        // deterministic calculation as the source of truth so a transient Foundry
        // issue does not prevent plan generation.
        return Task.FromResult(AllocateBudget(totalBudget, days, travelStyle));
    }

    private BudgetBreakdown AllocateBudget(decimal totalBudget, int days, string travelStyle)
    {
        // Adjust percentages based on travel style
        var (accomPct, foodPct, actPct, transPct, shopPct, emergPct) = travelStyle.ToLower() switch
        {
            "luxury" => (0.40m, 0.25m, 0.20m, 0.08m, 0.05m, 0.02m),
            "budget" => (0.25m, 0.30m, 0.25m, 0.10m, 0.05m, 0.05m),
            _ => (0.35m, 0.25m, 0.20m, 0.10m, 0.05m, 0.05m) // moderate
        };

        return new BudgetBreakdown
        {
            TotalBudget = totalBudget,
            Accommodation = totalBudget * accomPct,
            Food = totalBudget * foodPct,
            Activities = totalBudget * actPct,
            Transportation = totalBudget * transPct,
            Shopping = totalBudget * shopPct,
            Emergency = totalBudget * emergPct
        };
    }
}
