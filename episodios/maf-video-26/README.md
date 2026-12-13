# Ep. 26: LoopAgent, iterate until done

> ▶️ **Watch the video (PT-BR):** [Loop Engineering na Prática: Automatizando Loops com o Microsoft Agent Framework](https://www.youtube.com/watch?v=CcYWGa1q294&list=PLagWy4RVE5D-zG5tHWz5f_Vt8Mp6p1F--) · Part of the [Microsoft Agent Framework series](https://github.com/carlosmachel/maf-azurebrasil-hub) on AzureBrasil.Cloud, with code for every episode.

A console demo of `LoopAgent` (from `Microsoft.Agents.AI.Harness`) on top of a Microsoft Foundry model. The scenario is a CI bot fixing a broken build, and the same idea runs with four different ways of deciding when the loop should stop.

## The four loops

| # | Stop condition | Building blocks |
|---|---|---|
| 1 | The agent writes the completion marker `<promise>BUILD_FIXED</promise>` (Ralph-style). Each attempt starts in a fresh session and gets the previous attempt back through `{last_response}`. | `CompletionMarkerLoopEvaluator`, `FreshContextPerIteration` |
| 2 | A C# predicate: keep going while the todo checklist built from the build log still has open items. | `DelegateLoopEvaluator`, `TodoProvider` |
| 3 | An AI judge (a synthetic tech lead) approves only if the fix addresses the root cause, not just the symptom. | `AIJudgeLoopEvaluator` |
| 4 | Loop plus approval heuristics: the merge tool requires approval, and an auto-approval rule lets the loop finish once the build is green. | `ApprovalRequiredAIFunction`, `ToolApprovalAgentOptions.AutoApprovalRules` |

The build tool and its logs are simulated in [`BuildTools.cs`](src/LoopAgentDemo/BuildTools.cs) so the demo runs on its own: the first `RunBuild` call fails and the next ones pass.

## Run

Requirements: .NET 10 SDK, a Microsoft Foundry project with a model deployment, and `az login` (the app uses `AzureCliCredential`).

```bash
cp src/LoopAgentDemo/.env.sample src/LoopAgentDemo/.env   # fill in the values
dotnet run --project src/LoopAgentDemo
```

| Variable | Example |
|---|---|
| `AZURE_AI_PROJECT_ENDPOINT` | `https://<resource>.services.ai.azure.com/api/projects/<project>` |
| `AZURE_AI_MODEL_DEPLOYMENT_NAME` | `gpt-5.4` (default) |
