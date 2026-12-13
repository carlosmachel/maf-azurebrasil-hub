using Azure.AI.Extensions.OpenAI;
using Azure.AI.Projects;
using Azure.AI.Projects.Agents;
using Azure.Identity;
using dotenv.net;
using OpenAI.Files;
using OpenAI.Responses;
using OpenAI.VectorStores;

DotEnv.Load();

var projectEndpoint = Environment.GetEnvironmentVariable("PROJECT_ENDPOINT")
    ?? throw new InvalidOperationException(
        "Set the PROJECT_ENDPOINT environment variable (e.g.: https://<resource>.services.ai.azure.com/api/projects/<project>).");
var modelDeployment = Environment.GetEnvironmentVariable("MODEL_DEPLOYMENT_NAME")
    ?? throw new InvalidOperationException("Set the MODEL_DEPLOYMENT_NAME environment variable with your model deployment name.");

AIProjectClient projectClient = new(
    endpoint: new Uri(projectEndpoint),
    tokenProvider: new DefaultAzureCredential());

OpenAIFileClient fileClient = projectClient.ProjectOpenAIClient.GetOpenAIFileClient();
ProjectVectorStoresClient vectorStoreClient = projectClient.ProjectOpenAIClient.GetProjectVectorStoresClient();

var dataDir = Path.Combine(AppContext.BaseDirectory, "Data");

Console.WriteLine("Creating knowledge bases (vector stores)...");
var commonVectorStoreId = CreateVectorStoreFromFile("common-knowledge", Path.Combine(dataDir, "common-knowledge.md"));
var user1VectorStoreId = CreateVectorStoreFromFile("personal-knowledge-ana", Path.Combine(dataDir, "user1-notes.md"));
var user2VectorStoreId = CreateVectorStoreFromFile("personal-knowledge-bruno", Path.Combine(dataDir, "user2-notes.md"));
Console.WriteLine($"  common={commonVectorStoreId} | ana={user1VectorStoreId} | bruno={user2VectorStoreId}");

// The agent is created ONCE with {{...}} placeholders. The common knowledge base stays fixed in
// the vector_store_ids array; the personal knowledge base and the user name are resolved on every
// call, using the values the backend knows about the moment the user's session starts.
DeclarativeAgentDefinition agentDefinition = new(model: modelDeployment)
{
    Instructions =
        "You are Contoso's internal assistant. The current user is named {{userName}}; "
        + "greet them by name before answering. Use the common knowledge base for general "
        + "company questions and the user's personal knowledge base for questions specific "
        + "to them, combining both when needed.",
    Tools =
    {
        ResponseTool.CreateFileSearchTool(vectorStoreIds: [commonVectorStoreId, "{{userVectorStoreId}}"])
    },
    StructuredInputs =
    {
        ["userName"] = new StructuredInputDefinition { Description = "Name of the logged-in user", IsRequired = true },
        ["userVectorStoreId"] = new StructuredInputDefinition
            { Description = "ID of the current user's personal knowledge base", IsRequired = true }
    }
};

ProjectsAgentVersion agentVersion = projectClient.AgentAdministrationClient.CreateAgentVersion(
    agentName: "structured-inputs-demo",
    options: new ProjectsAgentVersionCreationOptions(agentDefinition));
Console.WriteLine($"Agent created: {agentVersion.Name} (version {agentVersion.Version})");

AgentReference agentRef = new(name: agentVersion.Name, version: agentVersion.Version);
ProjectResponsesClient responseClient = projectClient.ProjectOpenAIClient.GetProjectResponsesClientForAgent(agentRef);

const string question = "What is my current project and what are the IT support hours?";
RunUserSession(userName: "Ana", userVectorStoreId: user1VectorStoreId, question);
RunUserSession(userName: "Bruno", userVectorStoreId: user2VectorStoreId, question);

void RunUserSession(string userName, string userVectorStoreId, string question)
{
    Console.WriteLine();
    Console.WriteLine($"=== Simulated login session: {userName} ===");

    // These two values are exactly what the backend would inject when starting the agent for the
    // logged-in user: their name and the ID of their personal knowledge base.
    CreateResponseOptions responseOptions = new();
    responseOptions.InputItems.Add(ResponseItem.CreateUserMessageItem(question));
    responseOptions.Patch.Set("$.structured_inputs[\"userName\"]"u8, BinaryData.FromObjectAsJson(userName));
    responseOptions.Patch.Set("$.structured_inputs[\"userVectorStoreId\"]"u8, BinaryData.FromObjectAsJson(userVectorStoreId));

    ResponseResult response = responseClient.CreateResponse(responseOptions);
    Console.WriteLine(response.GetOutputText());
}

string CreateVectorStoreFromFile(string name, string filePath)
{
    using FileStream stream = File.OpenRead(filePath);
    OpenAIFile uploadedFile = fileClient.UploadFile(stream, Path.GetFileName(filePath), FileUploadPurpose.Assistants);

    VectorStoreCreationOptions options = new() { Name = name };
    options.FileIds.Add(uploadedFile.Id);
    VectorStore vectorStore = vectorStoreClient.CreateVectorStore(options);

    while (vectorStore.FileCounts.InProgress > 0)
    {
        Thread.Sleep(500);
        vectorStore = vectorStoreClient.GetVectorStore(vectorStore.Id);
    }

    return vectorStore.Id;
}
