# Concierge da Loja de Jaquetas: dando memória persistente a um agente com Microsoft Agent Framework (.NET), EF Core e SQL Server

> ▶️ **Watch the video (PT-BR):** [Agente que não esquece: memória persistente com Agent Framework, EF Core e SQL Server](https://www.youtube.com/watch?v=35wcanUtSJ0&list=PLagWy4RVE5D-zG5tHWz5f_Vt8Mp6p1F--) · Part of the [Microsoft Agent Framework series](https://github.com/carlosmachel/maf-azurebrasil-hub) on AzureBrasil.Cloud, with code for every episode.

Migração fiel do artigo [*"Give Your E-Commerce App a Memory"*](https://techcommunity.microsoft.com/blog/azuredevcommunityblog/give-your-e-commerce-app-a-memory-adding-agents-that-actually-remember-your-cust/4524021) (Microsoft Tech Community) — mesma vitrine (e-commerce de jaquetas), mesma ideia central, agora no molde nativo do **Microsoft Agent Framework .NET**. A ideia deste vídeo é comparativa: mostrar lado a lado como a mesma solução fica em Python (artigo original) e em .NET.

## O problema (o mesmo do artigo)

Segunda-feira, você conta pro assistente que procura uma jaqueta corta-vento, preta, pra andar de bike na cidade. Quarta-feira, você volta e pergunta "me mostra mais opções como discutimos" — e o assistente não faz a menor ideia do que você está falando. Cada conversa começa do zero.

## A solução

Um agente que **lembra** — entre sessões, entre execuções do processo, sem repetir pergunta. A peça central é um *history provider* que carrega e salva o histórico da conversa automaticamente, plugado no framework — o agente em si não sabe (nem precisa saber) que existe um banco por trás.

## Do artigo pro .NET: a tradução

O artigo usa Python e implementa `BaseHistoryProvider`, com dois métodos que o framework chama sozinho:

```python
from agent_framework import BaseHistoryProvider, Message

class CommerceHistoryProvider(BaseHistoryProvider):
    async def get_messages(self, session_id, **kwargs) -> list[Message]:
        # SELECT ... FROM ChatHistory WHERE SessionId = ? ORDER BY CreatedAt
        ...

    async def save_messages(self, session_id, messages, **kwargs) -> None:
        # INSERT INTO ChatHistory (...) VALUES (...)
        ...

agent = Agent(client=chat_client, context_providers=[CommerceHistoryProvider()])
```

O Microsoft Agent Framework **.NET** já tem o molde equivalente pronto — `ChatHistoryProvider` — com uma implementação nativa pra Cosmos DB (`CosmosChatHistoryProvider`). Este projeto é o equivalente para **SQL Server**:

```csharp
public sealed class SqlChatHistoryProvider(string connectionString) : ChatHistoryProvider
{
    protected override async ValueTask<IEnumerable<ChatMessage>> ProvideChatHistoryAsync(
        InvokingContext context, CancellationToken ct = default)
    {
        // EF Core: context.ChatHistory.Where(m => m.SessionId == sessionId).OrderBy(m => m.CreatedAt)
    }

    protected override async ValueTask StoreChatHistoryAsync(
        InvokedContext context, CancellationToken ct = default)
    {
        // EF Core: context.ChatHistory.AddRange(...); await context.SaveChangesAsync();
    }
}
```

A persistência é via **EF Core** (`Microsoft.EntityFrameworkCore.SqlServer`), não SQL cru — `Database.cs` fala com um `JacketConciergeDbContext` (`Users` / `Sessions` / `ChatHistory` / `Jackets`) usando LINQ, e o schema é criado automaticamente no início via `EnsureCreatedAsync`.

| Python (artigo) | .NET (este projeto) |
|---|---|
| `BaseHistoryProvider` | `ChatHistoryProvider` |
| `get_messages()` | `ProvideChatHistoryAsync()` |
| `save_messages()` | `StoreChatHistoryAsync()` |
| `context_providers=[...]` | `ChatClientAgentOptions.ChatHistoryProvider` |
| `session_id` passado por fora | `session_id` guardado no `AgentSession.StateBag` |

A diferença de design que vale a pena notar no vídeo: o .NET **força** você a não guardar estado de sessão dentro da própria classe do provider (ele é reusado por todas as sessões) — o lugar certo é o `StateBag` da `AgentSession`. É um detalhe que o artigo em Python não precisa lidar da mesma forma.

## Arquitetura

```
Console (.NET) → ChatClientAgent (Azure AI Foundry) → SqlChatHistoryProvider → EF Core → SQL Server
                                                                                    │
                                                                                    ├── Users
                                                                                    ├── Sessions
                                                                                    ├── ChatHistory
                                                                                    └── Jackets (catálogo)
```

- `SqlChatHistoryProvider.cs` — o history provider custom (o coração do vídeo).
- `JacketConciergeDbContext.cs` — entidades (`UserEntity`, `SessionEntity`, `ChatHistoryEntity`, `JacketEntity`) e o `DbContext`.
- `Database.cs` — acesso via EF Core/LINQ (sem SQL cru); schema criado com `EnsureCreatedAsync` na primeira execução.
- `JacketCatalog.cs` — catálogo de jaquetas + um `Recommend()` bem simples (contagem de palavras-chave), equivalente ao `score_products()` do artigo.
- `Program.cs` — loop de chat no console, com login por usuário e comando `recomendar`.
- `slides/index.html` — slide deck autocontido pra apresentar no vídeo (abra direto no navegador; `↓`/`↑`, `PageDown`/`PageUp` ou clique nos pontos de navegação para trocar de slide).
- `demo-script.md` — roteiro de gravação, com timestamps e referência a cada slide.

## Pré-requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- Docker Desktop (para o SQL Server local)
- Um projeto no [Azure AI Foundry](https://ai.azure.com/) com um modelo já implantado (ex.: `gpt-5-mini`)
- Azure CLI autenticado (`az login`)

## Configuração

### 1. SQL Server local

```bash
cp .env.example .env
# edite .env e defina MSSQL_SA_PASSWORD
docker compose up -d
```

### 2. Variáveis do agente

```bash
cp src/JacketConcierge/.env.sample src/JacketConcierge/.env
```

```env
FOUNDRY_PROJECT=https://<seu-projeto>.services.ai.azure.com/api/projects/<projeto>
DEPLOYMENT_NAME=gpt-5-mini
SQL_CONNECTION_STRING=Server=localhost,1433;Database=JacketConcierge;User Id=sa;Password=<mesma senha do .env>;TrustServerCertificate=True;Encrypt=False;
```

O schema (`Users`, `Sessions`, `ChatHistory`, `Jackets`) e o catálogo de jaquetas são criados automaticamente na primeira execução — não precisa rodar migração à mão.

## Rodando

```bash
cd src/JacketConcierge
dotnet run
```

Faça login como `steve` ou `marla`, conte o que você procura, saia (`sair`) e rode `dotnet run` de novo com o mesmo login — o agente lembra, sem repetir pergunta. Peça `recomendar` pra ver a sugestão baseada no que você já contou. Troque de usuário pra ver que cada um tem seu próprio histórico e recomendação.

## O que ficou de fora (de propósito)

O artigo também mostra a "grow-up story": Docker local → Azure SQL Database, trocando só a connection string, sem mexer no provider. Não é o foco deste vídeo, mas vale reforçar: como `UseSqlServer(connectionString)` no EF Core aponta pro mesmo motor em qualquer lugar (Docker local ou Azure SQL Database), essa migração seria exatamente igual — zero mudança de código, só de `SQL_CONNECTION_STRING`.

## Licença

[MIT](LICENSE)
