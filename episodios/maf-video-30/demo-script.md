# Roteiro — O agente que não esquece: memória persistente com Microsoft Agent Framework (.NET), EF Core e SQL Server

> Baseado no artigo da Microsoft Tech Community *"Give Your E-Commerce App a Memory"* (Python + SQL Server). O fio condutor do vídeo é a comparação lado a lado: mesma vitrine (e-commerce de jaquetas), mesma arquitetura, molde nativo do .NET, persistência via EF Core em vez de SQL cru.
>
> Pré-gravação: `docker compose up -d` já rodando, `slides/index.html` aberto numa aba/janela (F11 pra tela cheia — `↓`/`↑` ou `PageDown`/`PageUp` navegam), editor aberto no repo, terminal com `az login` já feito. Tenha um usuário `steve` já "aquecido" no banco (com histórico prévio) caso queira pular direto pro "voltando depois" sem esperar a digitação ao vivo — mas o roteiro abaixo assume gravar do zero.

## 1. Gancho — o problema ao vivo (0:00–0:45)

**Slide:** [`s1` — título] → [`s2` — "Segunda-feira você conta. Quarta-feira ele esqueceu."]

- Antes de abrir o slide, mostra o problema acontecendo de verdade: roda o app com um usuário novo, conta uma preferência forte ("procuro uma jaqueta corta-vento, preta, pra andar de bike na cidade"), sai, troca de usuário (ou usa uma versão sem o `ChatHistoryProvider` preparada à parte) e pergunta nervosamente "lembra o que eu procurava?" — o agente não faz ideia.
- Corta pro slide `s2` e lê o cenário Monday/Wednesday em voz alta: "isso é o que a maioria dos agentes de chat faz por padrão".

## 2. O artigo (0:45–2:00)

**Slide:** [`s3` — "Baseado num artigo da Microsoft Tech Community"]

- Resume em 3 frases: assistente de compras em Python, Microsoft Agent Framework + FastAPI, memória guardada em SQL Server via um `BaseHistoryProvider` custom, recomendação de produto baseada no histórico.
- "Legal, só que aqui o canal é .NET — e a ideia deste vídeo é comparar de verdade, sem mudar a vitrine. Bora traduzir a arquitetura pro molde nativo do .NET, e trocar o SQL cru por EF Core."

## 3. A mesma vitrine (2:00–3:15)

**Slide:** [`s4` — "Mesma loja de jaquetas do artigo", cards do Steve e da Marla]

- Por que manter a vitrine: pra comparação valer, o domínio precisa ser o mesmo — categoria, cor, material, estilo são os eixos de gosto, do jeito que o artigo usa.
- Apresenta os dois personagens da demo, os mesmos do artigo: `steve` (corta-vento, preto, estilo urbano) e `marla` (puffer, colorida, estilo esportivo).

## 4. Arquitetura (3:15–4:30)

**Slide:** [`s5` — diagrama Console → ChatClientAgent → SqlChatHistoryProvider → SQL Server]

- Narra o diagrama: console dispara `RunAsync`, o `ChatClientAgent` chama o provider antes (carrega histórico) e depois (grava a nova troca), tudo em cima de tabelas `Users` / `Sessions` / `ChatHistory` / `Jackets` no SQL Server.
- Deixa claro que isso é automático — nenhuma linha em `Program.cs` chama "salvar histórico" na mão.

## 5. A tradução Python → .NET (4:30–6:30)

**Slide:** [`s6` — tabela de correspondência]

- Passa pela tabela: `BaseHistoryProvider` → `ChatHistoryProvider`, `get_messages`/`save_messages` → `ProvideChatHistoryAsync`/`StoreChatHistoryAsync`, `context_providers=[...]` → `ChatClientAgentOptions.ChatHistoryProvider`, `session_id` por fora → `AgentSession.StateBag`.
- Ponto de destaque: o .NET **já vem** com uma implementação equivalente pronta pra Cosmos DB (`CosmosChatHistoryProvider`) — "a gente tá construindo o irmão dela pra SQL Server, só que via EF Core em vez de SQL cru".

## 6. Code walkthrough (6:30–11:00)

**Slides:** [`s7` — código do provider] → [`s8` — código do EF Core]

Ordem sugerida na tela (editor, não só o slide — mostra o arquivo de verdade):

1. **[`SqlChatHistoryProvider.cs`](src/JacketConcierge/SqlChatHistoryProvider.cs)** — o coração do vídeo.
   - `ProvideChatHistoryAsync`: carrega as mensagens da sessão via EF Core, na ordem cronológica.
   - `StoreChatHistoryAsync`: grava a nova troca (pergunta + resposta) — só as mensagens novas, o framework já filtra o que veio do próprio provider.
   - `GetSessionId`: por que o id da sessão mora no `StateBag` da `AgentSession` e não num campo da classe — o provider é uma instância só, compartilhada entre todas as sessões/usuários. Esse é o "aha" de design pra quem já usou algo parecido em outro framework (destaque no slide `s7`).
2. **[`JacketConciergeDbContext.cs`](src/JacketConcierge/JacketConciergeDbContext.cs)** — mostra rapidamente as entidades (`UserEntity`, `SessionEntity`, `ChatHistoryEntity`, `JacketEntity`) e o `OnModelCreating` com o índice único em `Username` e a FK de `ChatHistory` pra `Sessions`.
3. **[`Database.cs`](src/JacketConcierge/Database.cs)** — agora 100% LINQ, sem `SqlCommand`/`cursor.execute`. Destaca `GetOrCreateSessionAsync` (slide `s8`): reaproveita a sessão mais recente do usuário — é isso que faz "sair e voltar amanhã" continuar a mesma conversa, sem precisar guardar o `session_id` em lugar nenhum fora do banco.
   - Menciona `EnsureCreatedAsync` vs. `dotnet ef migrations add` — por que aqui é `EnsureCreated` (console de demo, sem passo extra antes de gravar) e por que numa API real o caminho seria migrations de verdade.
4. **[`Program.cs`](src/JacketConcierge/Program.cs)** — o ponto de wiring:
   ```csharp
   AIAgent agent = client.AsAIAgent(new ChatClientAgentOptions
   {
       ChatHistoryProvider = new SqlChatHistoryProvider(connectionString),
       ChatOptions = new ChatOptions { ModelId = deploymentName, Instructions = "..." }
   });
   ```
   E logo depois: `session.StateBag.SetValue("SessionId", sessionId)` — a ponte entre o `Users`/`Sessions` do banco e o que o provider enxerga.
5. **[`JacketCatalog.cs`](src/JacketConcierge/JacketCatalog.cs)** — o `Recommend()`, versão simples do `score_products()` do artigo (nem eles mostraram a implementação real — a nossa é de propósito ingênua: contagem de palavras-chave).

## 7. Demo ao vivo (11:00–14:30)

**Slide:** [`s9` — "Sair. Voltar. Ele lembra.", roteiro da demo] — deixa esse slide como referência numa segunda tela ou volta pra ele entre os passos.

```bash
docker compose up -d
cd src/JacketConcierge
dotnet run
```

Roteiro de falas pra gravar:

1. Login `steve`. "Eu procuro uma jaqueta corta-vento, impermeável, preta, pra andar de bike na cidade — estilo urbano."
2. `recomendar` → mostra uma jaqueta corta-vento preta/urbana.
3. `sair`, mata o processo (prova que não é memória em RAM).
4. `dotnet run` de novo, login `steve` de novo — a mensagem de boas-vindas já mostra "já trocamos N mensagens antes". Pergunta "o que eu te contei que eu procurava?" — o agente responde sem você repetir nada.
5. `sair`, `dotnet run`, login `marla` — perfil oposto: "prefiro puffer bem quentinha, colorida, estilo esportivo, pra treinar no frio". `recomendar` → jaqueta completamente diferente da do `steve`.
6. Fecha o loop: "mesmo app, mesmo agente — mas cada um só vê o próprio histórico, e a recomendação muda com a pessoa. Exatamente o Steve e a Marla do artigo, agora em .NET."

## 8. Fechamento (14:30–15:30)

**Slide:** [`s10` — CTA]

- Recapitula por que isso importa: memória = agente que não trata cada conversa como um estranho batendo na porta pela primeira vez.
- Gancho pro próximo vídeo (opcional): "o artigo também mostra a virada pra produção — Docker local → Azure SQL Database, trocando só a connection string. Como aqui já é SQL Server puro via EF Core, é literalmente isso: zero mudança de código, só de `SQL_CONNECTION_STRING`. Fica pra próxima."
- Chama pra comentar/pull request no repo, aponta o slide de contato (QR code do LinkedIn, já mostrado no início).
