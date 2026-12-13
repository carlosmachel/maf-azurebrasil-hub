// ============================================================================
// JACKET CONCIERGE
//
// Migração do exemplo do artigo "Give Your E-Commerce App a Memory" (Microsoft
// Tech Community) pro molde nativo do Microsoft Agent Framework .NET — mesma
// vitrine (e-commerce de jaquetas), mesma ideia central (agente que lembra o
// cliente entre sessões via um history provider ligado ao SQL Server), agora
// via ChatHistoryProvider + EF Core em vez de BaseHistoryProvider + SQL cru.
// ============================================================================
using Azure.AI.Extensions.OpenAI;
using Azure.AI.Projects;
using Azure.Identity;
using dotenv.net;
using JacketConcierge;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

DotEnv.Load();

var foundryEndpoint = Environment.GetEnvironmentVariable("FOUNDRY_PROJECT")
    ?? throw new InvalidOperationException("Defina FOUNDRY_PROJECT no .env.");
var deploymentName = Environment.GetEnvironmentVariable("DEPLOYMENT_NAME") ?? "gpt-5-mini";
var connectionString = Environment.GetEnvironmentVariable("SQL_CONNECTION_STRING")
    ?? "Server=localhost,1433;Database=JacketConcierge;User Id=sa;Password=YourStrong!Passw0rd;TrustServerCertificate=True;Encrypt=False;";

await Database.EnsureSchemaAsync(connectionString);
await Database.EnsureCatalogSeedAsync(connectionString);

Console.Write("Login (ex.: steve, marla): ");
var username = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();
if (string.IsNullOrWhiteSpace(username))
{
    username = "steve";
}

var userId = await Database.GetOrCreateUserAsync(connectionString, username);
var sessionId = await Database.GetOrCreateSessionAsync(connectionString, userId);
var previousMessages = await Database.GetMessagesForSessionAsync(connectionString, sessionId);

Console.WriteLine(previousMessages.Count > 0
    ? $"\nBem-vindo(a) de volta, {username}! Já trocamos {previousMessages.Count} mensagens antes — não precisa repetir o que já me contou."
    : $"\nOi, {username}! Primeira vez por aqui — me conta que tipo de jaqueta você procura.");

var credential = new AzureCliCredential();
AIProjectClient client = new(new Uri(foundryEndpoint), credential);

// A Responses API do Foundry, por padrão, guarda a conversa no servidor
// (store=true) e devolve um ConversationId. Isso conflita com o
// ChatHistoryProvider abaixo, que também quer ser dono do histórico — por
// isso desligamos o armazenamento server-side aqui.
#pragma warning disable MAAI001 // AsIChatClientWithStoredOutputDisabled ainda é experimental nesse pacote preview.
IChatClient chatClient = client
    .GetProjectOpenAIClient()
    .GetProjectResponsesClient()
    .AsIChatClientWithStoredOutputDisabled(deploymentName);
#pragma warning restore MAAI001

AIAgent agent = chatClient.AsAIAgent(new ChatClientAgentOptions
{
    Name = "JacketConcierge",
    ChatHistoryProvider = new SqlChatHistoryProvider(connectionString),
    ChatOptions = new ChatOptions
    {
        Instructions = """
            Você é o concierge de uma loja de jaquetas. Ajude o cliente a
            descobrir a jaqueta ideal: pergunte sobre categoria (corta-vento,
            parka, jaqueta jeans, puffer, bomber, trench coat...), cor,
            material e estilo (casual, urbano, esportivo, formal). Lembre o
            que ele já contou em conversas anteriores e nunca peça pra ele
            repetir uma preferência que já disse antes. Seja atencioso e
            direto, como um bom vendedor de loja de bairro.
            """
    }
});

AgentSession session = await agent.CreateSessionAsync();
session.StateBag.SetValue("SessionId", sessionId);

Console.WriteLine("Digite 'recomendar' pra pedir uma sugestão, ou 'sair' pra encerrar.\n");

while (true)
{
    Console.Write("> ");
    var input = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(input))
    {
        continue;
    }

    if (input.Trim().Equals("sair", StringComparison.OrdinalIgnoreCase))
    {
        break;
    }

    if (input.Trim().Equals("recomendar", StringComparison.OrdinalIgnoreCase))
    {
        var history = await Database.GetMessagesForSessionAsync(connectionString, sessionId);
        var match = JacketCatalog.Recommend(history);
        Console.WriteLine(match is null
            ? "Ainda não sei o suficiente sobre o seu gosto — me conta mais!\n"
            : $"\n🧥 {match.Value.Jacket.Name} ({match.Value.Jacket.Category}, {match.Value.Jacket.Color}) — {match.Value.Jacket.Material}, estilo {match.Value.Jacket.Style}. R$ {match.Value.Jacket.PriceBrl:F2}\n");
        continue;
    }

    var response = await agent.RunAsync(input, session);
    Console.WriteLine($"{response}\n");
}
