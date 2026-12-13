# Ep. 16: Workflows, agent-based vs. executor-based

> ▶️ **Watch the video (PT-BR):** [Microsoft Agent Framework: Introdução a Workflows, Executores e Associações](https://www.youtube.com/watch?v=6VqjjePqUK0&list=PLagWy4RVE5D-zG5tHWz5f_Vt8Mp6p1F--) · Part of the [Microsoft Agent Framework series](https://github.com/carlosmachel/maf-azurebrasil-hub) on AzureBrasil.Cloud, with code for every episode.

Two small programs that build the same kind of pipeline with `Microsoft.Agents.AI.Workflows`, one with plain C# executors and one with AI agents, so you can compare both styles side by side.

## Projects

| Project | What it does | Needs Azure? |
|---|---|---|
| [`src/ExecutorWorkflow`](src/ExecutorWorkflow) | Three custom `Executor<string,string>` steps (`SanitizeText` → `SentimentAnalysis` → `Summary`) wired with `WorkflowBuilder.AddEdge`, run with `InProcessExecution.RunStreamingAsync`, printing each `ExecutorCompletedEvent`. | No |
| [`src/AgentWorkflow`](src/AgentWorkflow) | A customer feedback pipeline with three `ChatClientAgent`s: sentiment/category analysis → reply draft → quality review (approve or revise). | Yes (Azure OpenAI) |

## Run

Requirements: .NET 10 SDK. For `AgentWorkflow`, an Azure OpenAI deployment and `az login` (`DefaultAzureCredential`).

```bash
dotnet run --project src/ExecutorWorkflow

cp src/AgentWorkflow/.env.sample src/AgentWorkflow/.env   # fill in the values
dotnet run --project src/AgentWorkflow
```

| Variable | Example |
|---|---|
| `AZURE_OPENAI_ENDPOINT` | `https://<resource>.openai.azure.com/` |
| `AZURE_OPENAI_DEPLOYMENT_NAME` | `gpt-4o-mini` (default) |
