# Copilot instructions for this repository

## Build, run, and validation

This solution uses **.NET 9** and is organized as a single solution:

```powershell
dotnet build .\TravelPlanner.sln
dotnet run --project .\src\TravelPlanner.Api\TravelPlanner.Api.csproj
dotnet run --project .\src\TravelPlanner.WebJob\TravelPlanner.WebJob.csproj
dotnet publish .\src\TravelPlanner.WebJob\TravelPlanner.WebJob.csproj -c Release -o .\src\TravelPlanner.WebJob\bin\Release\net9.0\publish
```

End-to-end execution requires the Azure settings for Service Bus, Cosmos DB, and the Agent endpoint/model to be populated (normally via `azd` deployment output or local secrets/config).

`dotnet test .\TravelPlanner.sln` is the standard solution-level test entry point, but there is **no dedicated test project checked in right now**. When tests are added, run a single test with:

```powershell
dotnet test .\path\to\Your.Tests.csproj --filter "FullyQualifiedName~YourTestName"
```

There is no separate lint/format command or config checked into the repo today; rely on the existing SDK/analyzer feedback from `dotnet build`.

## High-level architecture

- `src\TravelPlanner.Api` is the ASP.NET Core front door. It serves the static web UI from `wwwroot\index.html` and exposes `/api/travel-plans`, `/api/travel-plans/{taskId}`, `/api/travel-plans/{taskId}/result`, and `/health`.
- `src\TravelPlanner.WebJob` is the long-running worker. It listens to the `travel-plans` Service Bus queue, executes the AI workflow in the background, updates progress, and persists results.
- `src\TravelPlanner.Shared` is the shared core. It contains domain models, task status constants, queue message contracts, external service clients, Azure AI Foundry agent wrappers, and the `TravelPlanningWorkflow` orchestrator.
- The request flow is intentionally asynchronous: the API creates a `TaskStatus` record in Cosmos DB, enqueues a `TravelPlanMessage`, returns `202 Accepted`, and the UI polls for completion.
- The travel planning workflow is a four-phase pipeline in `TravelPlanningWorkflow`:  
  1. currency, weather, and local knowledge gathering in parallel  
  2. itinerary generation  
  3. budget optimization  
  4. final itinerary assembly
- Infrastructure is provisioned with **azd + Bicep** from `infra\main.bicep`. `azd up` deploys the API and Azure resources; the Continuous WebJob is published separately and uploaded afterward.

## Key conventions

- Preserve the **async request-reply** pattern. Do not move itinerary generation into the API request path; long-running Agent Framework work belongs in the WebJob.
- The repo now targets the **Microsoft Agent Framework GA Foundry stack** (`Microsoft.Agents.AI.Foundry` `1.1.0`). Keep changes aligned with the existing Foundry-backed `AIProjectClient` / `AIAgent.RunAsync(...)` flow and do not reintroduce rc5-era `Microsoft.Agents.AI.AzureAI` APIs.
- `TaskStatus` is stored in Cosmos with a lowercase `id` field that mirrors `TaskId`. Use the task id as the partition key. Completed itinerary documents use `${taskId}_result`.
- Task/status documents are intentionally ephemeral: both task status and final result use a **24-hour TTL** (`86400` seconds).
- Keep configuration names consistent across API, WebJob, and infrastructure: `ServiceBus__Namespace`, `ServiceBus__QueueName`, `CosmosDb__Endpoint`, `CosmosDb__DatabaseName`, `CosmosDb__ContainerName`, `Agent__AzureOpenAIEndpoint`, `Agent__ModelDeploymentName`, and `App__BaseUrl`.
- Both the API and the WebJob prefer **managed identity** for Azure access and only fall back to connection-string settings for local development.
- Shared contracts belong in `TravelPlanner.Shared`; when changing request/response shapes or status fields, update both the API and worker paths so queue payloads, Cosmos documents, and UI polling stay aligned.
- Phase 1 data gathering is intentionally **best-effort**: currency, weather, and local-knowledge failures log warnings and the workflow continues. Later orchestration failures should still fail the task.
- The Service Bus processor is deliberately conservative: `MaxConcurrentCalls = 1`, manual message completion, and the deployment guidance uses `WEBJOBS_RUN_ONCE=true` to reduce duplicate processing.
