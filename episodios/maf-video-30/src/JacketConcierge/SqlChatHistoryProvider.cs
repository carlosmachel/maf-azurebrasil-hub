using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace JacketConcierge;

// Tradução direta do BaseHistoryProvider (Python) do artigo pro molde nativo do
// Microsoft Agent Framework .NET:
//   get_messages()  -> ProvideChatHistoryAsync (carrega o histórico da sessão)
//   save_messages() -> StoreChatHistoryAsync    (grava a nova troca de mensagens)
// O framework chama a primeira antes de cada RunAsync e a segunda depois — igual
// ao artigo, só que aqui a Microsoft já entrega o "molde" pronto (ChatHistoryProvider),
// com uma implementação equivalente já pronta pra Cosmos DB. Essa classe é o
// equivalente pra SQL Server.
public sealed class SqlChatHistoryProvider(string connectionString) : ChatHistoryProvider
{
    protected override async ValueTask<IEnumerable<ChatMessage>> ProvideChatHistoryAsync(
        InvokingContext context, CancellationToken cancellationToken = default)
    {
        var sessionId = GetSessionId(context.Session);
        if (sessionId is null)
        {
            return [];
        }

        var rows = await Database.GetMessagesForSessionAsync(connectionString, sessionId, cancellationToken);
        return rows.Select(row => new ChatMessage(new ChatRole(row.Role), row.Content));
    }

    protected override async ValueTask StoreChatHistoryAsync(
        InvokedContext context, CancellationToken cancellationToken = default)
    {
        var sessionId = GetSessionId(context.Session);
        if (sessionId is null)
        {
            return;
        }

        var toStore = context.RequestMessages
            .Concat(context.ResponseMessages ?? [])
            .Where(m => !string.IsNullOrWhiteSpace(m.Text))
            .Select(m => (Role: m.Role.Value, Content: m.Text!));

        await Database.AppendMessagesAsync(connectionString, sessionId, toStore, cancellationToken);
    }

    // Igual o artigo faz questão de frisar: o provider é reusado entre sessões
    // diferentes, então o id da sessão não pode morar num campo da classe — ele
    // vive no StateBag da AgentSession (Program.cs seta isso logo após criar a sessão).
    private static string? GetSessionId(AgentSession? session) =>
        session is not null && session.StateBag.TryGetValue<string>("SessionId", out var id)
            ? id
            : null;
}
