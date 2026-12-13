# Ep. 24: Structured inputs in Microsoft Foundry

> ▶️ **Watch the video (PT-BR):** [Structured Inputs no Microsoft Foundry: Um Agente para Múltiplos Usuários em C#](https://www.youtube.com/watch?v=DOoH55VCXPc&list=PLagWy4RVE5D-zG5tHWz5f_Vt8Mp6p1F--) · Part of the [Microsoft Agent Framework series](https://github.com/carlosmachel/maf-azurebrasil-hub) on AzureBrasil.Cloud, with code for every episode.

Two equivalent samples showing how to use Foundry's [structured inputs](https://learn.microsoft.com/azure/foundry/agents/how-to/structured-inputs)
to serve one declarative agent to multiple users, each with their own personal knowledge base:

- [`src/StructuredInputs`](src/StructuredInputs) - direct usage of the Azure AI Projects SDK.
- [`src/StructuredInputsAgentFramework`](src/StructuredInputsAgentFramework) - the same scenario built on top of the [Microsoft Agent Framework](https://github.com/microsoft/agent-framework).

## Run

Requirements: .NET 10 SDK, a Microsoft Foundry project with a model deployment, and `az login` (`DefaultAzureCredential`). Each project creates three vector stores from the files in its `Data/` folder (a common knowledge base plus one personal base for Ana and one for Bruno).

```bash
cp src/StructuredInputs/.env.sample src/StructuredInputs/.env   # fill in the values
dotnet run --project src/StructuredInputs
# or the Agent Framework version
cp src/StructuredInputsAgentFramework/.env.sample src/StructuredInputsAgentFramework/.env
dotnet run --project src/StructuredInputsAgentFramework
```

| Variable | Example |
|---|---|
| `PROJECT_ENDPOINT` | `https://<resource>.services.ai.azure.com/api/projects/<project>` |
| `MODEL_DEPLOYMENT_NAME` | `gpt-5.4-mini` |
