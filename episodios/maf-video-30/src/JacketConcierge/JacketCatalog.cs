namespace JacketConcierge;

public sealed record Jacket(string Name, string Category, string Color, string Material, string Style, decimal PriceBrl)
{
    public string Tags => $"{Category} {Color} {Material} {Style}".ToLowerInvariant();
}

// Catálogo de uma loja de jaquetas fictícia + um "score_products()" bem
// simples, no mesmo espírito de simplicidade do artigo: conta quantas palavras do
// perfil de cada jaqueta aparecem no que o cliente já disse na conversa.
public static class JacketCatalog
{
    public static readonly IReadOnlyList<Jacket> Seed =
    [
        new("Corta-vento Preto Urbano", "Corta-vento", "Preto", "Nylon", "Urbano", 189.90m),
        new("Parka Verde Militar", "Parka", "Verde", "Algodão", "Casual", 349.90m),
        new("Jaqueta Jeans Clássica", "Jaqueta Jeans", "Azul", "Denim", "Casual", 219.90m),
        new("Puffer Vermelha Inverno", "Puffer", "Vermelho", "Poliéster", "Esportivo", 279.90m),
        new("Bomber Marrom Vintage", "Bomber", "Marrom", "Couro Sintético", "Urbano", 399.90m),
        new("Trench Coat Bege Elegante", "Trench Coat", "Bege", "Algodão", "Formal", 459.90m),
        new("Corta-vento Amarelo Trilha", "Corta-vento", "Amarelo", "Nylon Impermeável", "Esportivo", 199.90m),
        new("Puffer Azul Petróleo", "Puffer", "Azul", "Poliéster", "Casual", 289.90m),
        new("Bomber Preto Aviador", "Bomber", "Preto", "Couro", "Urbano", 449.90m),
        new("Softshell Cinza Trilha", "Softshell", "Cinza", "Poliéster", "Esportivo", 259.90m),
    ];

    public static (Jacket Jacket, int Score)? Recommend(IReadOnlyList<(string Role, string Content)> history)
    {
        var userText = string.Join(' ', history
                .Where(m => m.Role.Equals("user", StringComparison.OrdinalIgnoreCase))
                .Select(m => m.Content))
            .ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(userText))
        {
            return null;
        }

        var best = Seed
            .Select(jacket => (Jacket: jacket, Score: ScoreAgainst(jacket, userText)))
            .OrderByDescending(r => r.Score)
            .First();

        return best.Score > 0 ? best : null;
    }

    private static int ScoreAgainst(Jacket jacket, string userText)
    {
        var tags = jacket.Tags.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return tags.Count(tag => tag.Length > 3 && userText.Contains(tag, StringComparison.Ordinal));
    }
}
