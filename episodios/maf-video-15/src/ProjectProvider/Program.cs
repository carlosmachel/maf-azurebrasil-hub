using Azure.AI.Extensions.OpenAI;
using Azure.AI.Projects;
using Azure.AI.Projects.Agents;
using Azure.Identity;
using dotenv.net;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Foundry;

#pragma warning disable OPENAI001

DotEnv.Load();

string endpoint = Environment.GetEnvironmentVariable("AZURE_AI_PROJECT_ENDPOINT") ?? throw new InvalidOperationException("AZURE_AI_PROJECT_ENDPOINT is not set.");
string deploymentName = Environment.GetEnvironmentVariable("AZURE_AI_MODEL_DEPLOYMENT_NAME") ?? "gpt-5.4-mini";

AIProjectClient aiProjectClient = new(new Uri(endpoint), new DefaultAzureCredential());

ProjectsAgentVersion jokerAgent = await aiProjectClient.AgentAdministrationClient.CreateAgentVersionAsync(
    "JokerAgentVideo15",
    new ProjectsAgentVersionCreationOptions(new DeclarativeAgentDefinition(model: deploymentName) { Instructions = "You are extremely hilarious at telling jokes." }));

ProjectConversationsClient conversationsClient = aiProjectClient
    .GetProjectOpenAIClient() 
    .GetProjectConversationsClient();

ProjectConversation conversation = (await conversationsClient.CreateProjectConversationAsync().ConfigureAwait(false)).Value;

FoundryAgent agent = aiProjectClient.AsAIAgent(jokerAgent);

AgentSession session = await agent.CreateSessionAsync(conversation.Id);
AgentSession session2 = await agent.CreateSessionAsync();
AgentResponse response = await agent.RunAsync("Tell me a joke about a pirate.", session);

Console.WriteLine(response);
Console.WriteLine(await agent.RunAsync("Now add some emojis to the joke and tell it in the voice of a pirate's parrot.", session));

// Streaming with server-side conversation context.
await foreach (AgentResponseUpdate update in agent.RunStreamingAsync("Tell me another joke, but about a ninja this time.", session2))
{
    Console.Write(update);
}

Console.WriteLine();