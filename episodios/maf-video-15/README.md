# Ep. 15: Streaming with server-side conversation context

> ▶️ **Watch the video (PT-BR):** [Microsoft Foundry + Agent Framework no .NET: Agentes, Sessões e Streaming em C#](https://www.youtube.com/watch?v=i7IW_2en9Lc&list=PLagWy4RVE5D-zG5tHWz5f_Vt8Mp6p1F--) · Part of the [Microsoft Agent Framework series](https://github.com/carlosmachel/maf-azurebrasil-hub) on AzureBrasil.Cloud, with code for every episode.

A console app that creates a declarative agent in **Microsoft Foundry** and runs it through the **Microsoft Agent Framework** (`FoundryAgent`), keeping the conversation state on the server instead of in the client.

## What it shows

- Creating an agent version with `AIProjectClient.AgentAdministrationClient.CreateAgentVersionAsync` (a `DeclarativeAgentDefinition` with instructions).
- Creating a server-side `ProjectConversation` and binding an `AgentSession` to it with `agent.CreateSessionAsync(conversation.Id)`. The second question ("now add some emojis…") works because the context lives in Foundry.
- A second session without a conversation id, used with `RunStreamingAsync` to print the answer token by token.

## Run

Requirements: .NET 10 SDK, a Microsoft Foundry project with a model deployment, and `az login` (the app uses `DefaultAzureCredential`).

```bash
cp src/ProjectProvider/.env.sample src/ProjectProvider/.env   # fill in the values
dotnet run --project src/ProjectProvider
```

| Variable | Example |
|---|---|
| `AZURE_AI_PROJECT_ENDPOINT` | `https://<resource>.services.ai.azure.com/api/projects/<project>` |
| `AZURE_AI_MODEL_DEPLOYMENT_NAME` | `gpt-5.4-mini` (default) |
