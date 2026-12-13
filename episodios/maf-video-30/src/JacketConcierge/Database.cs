using Microsoft.EntityFrameworkCore;

namespace JacketConcierge;

// Camada de persistência via EF Core — Users, Sessions e ChatHistory.
// ChatHistory pertence a uma Sessions, que pertence a um Users — cada usuário
// tem seu próprio histórico isolado. EnsureCreatedAsync cria o schema na
// primeira execução (sem pasta de Migrations — proporcional ao escopo de um
// console de demo; numa API real, o caminho seria `dotnet ef migrations add`).
public static class Database
{
    public static async Task EnsureSchemaAsync(string connectionString, CancellationToken ct = default)
    {
        await using var context = NewContext(connectionString);
        await context.Database.EnsureCreatedAsync(ct);
    }

    public static async Task EnsureCatalogSeedAsync(string connectionString, CancellationToken ct = default)
    {
        await using var context = NewContext(connectionString);
        if (await context.Jackets.AnyAsync(ct))
        {
            return;
        }

        context.Jackets.AddRange(JacketCatalog.Seed.Select(jacket => new JacketEntity
        {
            Name = jacket.Name,
            Category = jacket.Category,
            Color = jacket.Color,
            Material = jacket.Material,
            Style = jacket.Style,
            PriceBrl = jacket.PriceBrl,
        }));
        await context.SaveChangesAsync(ct);
    }

    public static async Task<int> GetOrCreateUserAsync(string connectionString, string username, CancellationToken ct = default)
    {
        await using var context = NewContext(connectionString);

        var existing = await context.Users.FirstOrDefaultAsync(u => u.Username == username, ct);
        if (existing is not null)
        {
            return existing.Id;
        }

        var user = new UserEntity { Username = username };
        context.Users.Add(user);
        await context.SaveChangesAsync(ct);
        return user.Id;
    }

    // Equivalente ao get_or_create_session(user_id) do artigo: reaproveita a
    // sessão mais recente do usuário em vez de abrir uma nova a cada execução —
    // é isso que faz "sair e voltar amanhã" continuar na mesma conversa.
    public static async Task<string> GetOrCreateSessionAsync(string connectionString, int userId, CancellationToken ct = default)
    {
        await using var context = NewContext(connectionString);

        var existing = await context.Sessions
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (existing is not null)
        {
            return existing.Id;
        }

        var session = new SessionEntity { Id = Guid.NewGuid().ToString(), UserId = userId };
        context.Sessions.Add(session);
        await context.SaveChangesAsync(ct);
        return session.Id;
    }

    public static async Task<List<(string Role, string Content)>> GetMessagesForSessionAsync(
        string connectionString, string sessionId, CancellationToken ct = default)
    {
        await using var context = NewContext(connectionString);

        var rows = await context.ChatHistory
            .Where(m => m.SessionId == sessionId)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new { m.Role, m.Content })
            .ToListAsync(ct);

        return rows.Select(r => (r.Role, r.Content)).ToList();
    }

    public static async Task AppendMessagesAsync(
        string connectionString,
        string sessionId,
        IEnumerable<(string Role, string Content)> messages,
        CancellationToken ct = default)
    {
        await using var context = NewContext(connectionString);

        context.ChatHistory.AddRange(messages.Select(m => new ChatHistoryEntity
        {
            SessionId = sessionId,
            Role = m.Role,
            Content = m.Content,
        }));
        await context.SaveChangesAsync(ct);
    }

    private static JacketConciergeDbContext NewContext(string connectionString) =>
        new(JacketConciergeDbContextFactory.CreateOptions(connectionString));
}
