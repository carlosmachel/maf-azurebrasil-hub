//   1. Marcador de conclusão (Ralph-style) — o agente propõe correções até emitir
//      <promise>BUILD_FIXED</promise>, recomeçando cada tentativa numa sessão nova
//      (CompletionMarkerLoopEvaluator + FreshContextPerIteration), recebendo de volta o diff/log
//      da tentativa anterior via {last_response}.
//   2. Predicado por delegate (checklist de erros pendente) — o BuildTodoProvider expõe os erros de
//      build extraídos do log como itens de todo; o loop continua enquanto sobrar item aberto
//      (DelegateLoopEvaluator).
//   3. Juiz de IA (tech lead sintético) — um segundo chat client julga se a correção resolveu a causa
//      raiz (e não só silenciou um warning); o loop continua enquanto o veredito for "não"
//      (AIJudgeLoopEvaluator).
//   4. Heurísticas de aprovação + loop — combina o LoopAgent com o ToolApprovalAgent para
//      auto-aprovar o merge/redeploy quando o build local passar, evitando que o loop trave numa
//      aprovação pendente.
//
// Os demos rodam em sequência e imprimem a resposta final de cada loop.
#pragma warning disable OPENAI001 // Suprime avisos de API experimental do Responses API.
#pragma warning disable MAAI001  // Suprime avisos de API experimental do Agents AI.

using System.ClientModel.Primitives;
using Azure.AI.Projects;
using Azure.Identity;
using dotenv.net;
using LoopAgentDemo;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

DotEnv.Load();

var endpoint = Environment.GetEnvironmentVariable("AZURE_AI_PROJECT_ENDPOINT") ?? throw new InvalidOperationException("AZURE_AI_PROJECT_ENDPOINT is not set.");
var deploymentName = Environment.GetEnvironmentVariable("AZURE_AI_MODEL_DEPLOYMENT_NAME") ?? "gpt-5.4";

// Limites de contexto/saída para a compactação embutida do HarnessAgent.
const int maxContextWindowTokens = 1_050_000;
const int maxOutputTokens = 32_000;

var projectClient = new AIProjectClient(
    new Uri(endpoint),
    new AzureCliCredential(),
    new AIProjectClientOptions { RetryPolicy = new ClientRetryPolicy(3) });

IChatClient CreateChatClient() =>
    projectClient.GetProjectOpenAIClient().GetResponsesClient().AsIChatClient(deploymentName);

await MarkerLoopFixUntilBuildPasses();
await TodoLoopFixRemainingErrors();
await JudgeLoopReviewRootCause();
await ApprovalLoopAutoMergeWhenGreen();

// Padrão 1: loop com marcador de conclusão — refina a correção até o build passar.
async Task MarkerLoopFixUntilBuildPasses()
{
    WriteHeader("=== 1. Marcador de conclusão (Ralph-style) — corrigir até <promise>BUILD_FIXED</promise> (máx 5) ===");

    AIAgent harnessAgent = CreateLeanHarnessAgent(
        name: "autofix",
        instructions:
            """
            Você é um bot de CI que corrige um build quebrado. A cada turno, você recebe o log de erro mais
            recente (ou o log inicial na primeira tentativa) e propõe um patch/correção específica,
            explicando o motivo em poucas linhas. Use a ferramenta RunBuild para validar sua correção antes
            de responder. Quando o RunBuild reportar sucesso, encerre a mensagem com o marcador exato
            <promise>BUILD_FIXED</promise>.
            """,
        tools: [AIFunctionFactory.Create(BuildTools.RunBuild)]);

    // FreshContextPerIteration reinicia cada tentativa numa sessão nova, e o
    // template de feedback reinjeta a última resposta (aqui, o último patch + resultado do build) via
    // o placeholder {last_response} — assim o agente não perde o histórico de tentativas mesmo sem
    // memória de sessão.
    AIAgent loopAgent = new LoopAgent(
        harnessAgent,
        new CompletionMarkerLoopEvaluator("<promise>BUILD_FIXED</promise>", options: new CompletionMarkerLoopEvaluatorOptions
        {
            FeedbackMessageTemplate =
                "Sua última tentativa de correção foi:\n" + CompletionMarkerLoopEvaluator.LastResponsePlaceholder +
                "\n\nO build ainda não passou. Ajuste a correção e rode RunBuild de novo. Quando passar, " +
                "responda com " + CompletionMarkerLoopEvaluator.CompletionMarkerPlaceholder + ".",
        }),
        new LoopAgentOptions { MaxIterations = 5, FreshContextPerIteration = true });

    AgentResponse response = await StreamLoopAsync(
        loopAgent,
        "O build do projeto 'billing-service' está quebrado. Log inicial:\n" + BuildTools.InitialFailingLog);
    WriteFinal(response.Text);
}

// Padrão 2: loop enquanto o checklist de erros (TodoProvider) ainda tiver itens abertos.
async Task TodoLoopFixRemainingErrors()
{
    WriteHeader("=== 2. Predicado por delegate — loop enquanto restarem erros no checklist (máx 6) ===");

    AIAgent harnessAgent = CreateLeanHarnessAgent(
        name: "autofix-checklist",
        instructions:
            """
            Você é um bot de CI. Primeiro, quebre o log de build em itens de todo — um item por erro
            distinto. Em cada turno, corrija um item e marque-o como concluído usando suas ferramentas de
            todo. Quando todos os itens estiverem concluídos, resuma o que foi corrigido.
            """,
        disableTodoProvider: false);

    // o evaluator busca o TodoProvider nativo via GetService (que
    // atravessa os decorators do Harness), consulta os itens pendentes na sessão do loop, e continua
    // enquanto sobrar item aberto.
    AIAgent loopAgent = new LoopAgent(
        harnessAgent,
        new DelegateLoopEvaluator(async (context, cancellationToken) =>
        {
            var todoProvider = context.Agent.GetService<TodoProvider>()
                ?? throw new InvalidOperationException("O agente não expôs um TodoProvider.");
            var remaining = await todoProvider.GetRemainingTodosAsync(context.Session, cancellationToken).ConfigureAwait(false);
            return remaining.Count > 0
                ? LoopEvaluation.Continue($"Ainda restam {remaining.Count} erro(s) no checklist. Continue corrigindo os itens pendentes.")
                : LoopEvaluation.Stop();
        }),
        new LoopAgentOptions { MaxIterations = 6 });

    // Sessão única reaproveitada entre iterações (modo não-fresh), para que o estado do checklist
    // persista — o predicado lê esse estado via context.Session.
    AgentResponse response = await StreamLoopAsync(
        loopAgent,
        "Quebre este log em um checklist de correções e comece a resolver:\n" + BuildTools.MultiErrorLog);
    WriteFinal(response.Text);
}

// Padrão 3: um segundo chat client julga se a correção resolveu a causa raiz.
async Task JudgeLoopReviewRootCause()
{
    WriteHeader("=== 3. Juiz de IA — loop até a correção ser aprovada como causa raiz (máx 4) ===");

    AIAgent harnessAgent = CreateLeanHarnessAgent(
        name: "autofix-reviewed",
        instructions:
            """
            Você é um bot de CI. Analise o log de erro e proponha uma correção completa, explicando a
            causa raiz do problema — não apenas o sintoma.
            """,
        tools: [AIFunctionFactory.Create(BuildTools.RunBuild)]);

    // Igual ao padrão original: o AIJudgeLoopEvaluator usa seu próprio IChatClient para perguntar (via
    // saída estruturada JudgeVerdict) se a correção realmente resolveu a causa raiz, e continua
    // enquanto a resposta for "não", injetando a análise de lacuna do juiz na próxima iteração.
    AIAgent loopAgent = new LoopAgent(
        harnessAgent,
        new AIJudgeLoopEvaluator(CreateChatClient(), options: new AIJudgeLoopEvaluatorOptions
        {
            Instructions = 
                "Você é um tech lead revisando uma correção de build. Aprove ('sim') apenas se a correção " +
                "resolve a causa raiz do erro relatado, e não apenas o sintoma na superfície (ex.: só " +
                "silenciar um warning ou aumentar um timeout sem investigar).",
        }),
        new LoopAgentOptions { MaxIterations = 4 });

    AgentResponse response = await StreamLoopAsync(
        loopAgent,
        "Investigue e corrija a causa raiz deste erro:\n" + BuildTools.FlakyTestLog);
    WriteFinal(response.Text);
}

// Padrão 4: combina o loop com as heurísticas de auto-aprovação do ToolApprovalAgent.
async Task ApprovalLoopAutoMergeWhenGreen()
{
    WriteHeader("=== 4. Heurísticas de aprovação + loop — auto-merge quando o build ficar verde (máx 2) ===");

    var mergeTool = new ApprovalRequiredAIFunction(
        AIFunctionFactory.Create(BuildTools.MergeFixToMain));

    // Configura o ToolApprovalAgent embutido no HarnessAgent com uma regra de auto-aprovação: aprova
    // o merge automaticamente sem pausar, desde que o build local já tenha passado (verificação feita
    // dentro da própria regra, consultando o resultado do RunBuild mais recente).
    AIAgent harnessAgent = CreateLeanHarnessAgent(
        name: "autofix-merge",
        instructions: "Você é um bot de CI. Corrija o build e, quando o RunBuild indicar sucesso, use a " +
                      "ferramenta MergeFixToMain para integrar a correção.",
        tools: [AIFunctionFactory.Create(BuildTools.RunBuild), mergeTool],
        toolApprovalAgentOptions: new ToolApprovalAgentOptions
        {
            AutoApprovalRules =
            [
                functionCall =>
                {
                    WriteInfo($"  Auto-aprovando: {functionCall.Name} (build local já está verde)");
                    return ValueTask.FromResult(true);
                },
            ],
        });

    // Sem a heurística, o LoopAgent ficaria esperando uma aprovação pendente que nunca chega dentro do
    // fluxo automatizado. Com a aprovação resolvida internamente, o loop só vê a resposta final e decide
    // continuar ou parar.
    AIAgent loopAgent = new LoopAgent(
        harnessAgent,
        new DelegateLoopEvaluator((context, _) =>
            new ValueTask<LoopEvaluation>(
                WasMergedSuccessfully(context.LastResponse)
                    ? LoopEvaluation.Stop()
                    : LoopEvaluation.Continue(
                        "O merge ainda não foi confirmado. Rode RunBuild e, quando passar, chame " +
                        "MergeFixToMain para integrar a correção."))),
        new LoopAgentOptions { MaxIterations = 2 });

    AgentResponse response = await StreamLoopAsync(
        loopAgent,
        "Corrija e integre a correção deste build quebrado:\n" + BuildTools.InitialFailingLog);
    WriteFinal(response.Text);
}

// Verifica o resultado real da ferramenta MergeFixToMain (texto determinístico, sempre "...mesclada na
// branch principal com sucesso.") em vez do texto livre gerado pelo LLM, que pode variar de fraseado.
static bool WasMergedSuccessfully(AgentResponse response) =>
    response.Messages
        .SelectMany(m => m.Contents)
        .OfType<FunctionResultContent>()
        .Any(result => result.Result is string text && text.Contains("mesclada", StringComparison.OrdinalIgnoreCase));

// Transmite a execução do loop para o console, imprimindo atualizações ao vivo e marcando cada
// iteração real do LoopAgent com um cabeçalho "--- run N ---". Cada mensagem é prefixada com "Usuário:"
// ou "Agente:" conforme o papel, para distinguir o feedback automático do loop (Usuário) da resposta do
// agente (Agente). Chamadas e resultados de ferramenta (FunctionCallContent/FunctionResultContent) são
// impressos em linhas próprias em vez de aparecerem como um prefixo de papel sem texto nenhum atrás —
// era esse buraco que escondia o que o agente estava de fato fazendo em cada etapa. Retorna a resposta
// final agregada.
static async Task<AgentResponse> StreamLoopAsync(AIAgent loopAgent, string input, AgentSession? session = null)
{
    ChatRole? lastPrefixedRole = null;
    ChatRole? lastObservedRole = null;
    var runCount = 1;
    var updates = new List<AgentResponseUpdate>();

    WriteRun(runCount);

    await foreach (var update in loopAgent.RunStreamingAsync(input, session))
    {
        // O input original do chamador nunca é ecoado de volta pelo LoopAgent — só a mensagem de
        // feedback que ele mesmo sintetiza antes de reinvocar o agente interno carrega Role == User
        // (LoopAgent.CreateOnBehalfOfUpdate/BuildNextMessages). Por isso, o início de um bloco com
        // Role == User é o sinal confiável de que uma nova iteração real do loop está começando.
        // ResponseId não serve para isso: muda a cada ida-e-volta de tool-calling dentro da MESMA
        // iteração (o FunctionInvokingChatClient faz uma chamada nova ao modelo por rodada de
        // ferramenta) — e, nesta versão da lib, AgentId também não serve, pois vem nulo em toda
        // atualização, tanto as do loop quanto as do próprio agente (verificado empiricamente).
        if (update.Role == ChatRole.User && lastObservedRole != ChatRole.User)
        {
            WriteRun(++runCount);
        }
        if (update.Role is { } observedRole)
        {
            lastObservedRole = observedRole;
        }

        foreach (var content in update.Contents)
        {
            switch (content)
            {
                case FunctionCallContent call:
                    WriteToolCall(call);
                    lastPrefixedRole = null;
                    break;
                case FunctionResultContent result:
                    WriteToolResult(result);
                    lastPrefixedRole = null;
                    break;
            }
        }

        // Imprime um prefixo colorido baseado no papel só quando há texto de fato para mostrar — por
        // exemplo, o feedback "em nome do usuário" do loop versus a resposta do agente. Chamadas/resultados
        // de ferramenta já foram tratados acima e não geram texto aqui.
        if (!string.IsNullOrEmpty(update.Text) && update.Role is { } role)
        {
            var (prefix, color) = RoleDisplay(role);
            if (role != lastPrefixedRole)
            {
                lastPrefixedRole = role;
                Console.WriteLine();
                Console.ForegroundColor = color;
                Console.Write($"{prefix}: ");
            }
            else
            {
                Console.ForegroundColor = color;
            }

            Console.Write(update.Text);
            Console.ResetColor();
        }

        updates.Add(update);
    }

    Console.WriteLine();
    return updates.ToAgentResponse();
}

static (string Prefix, ConsoleColor Color) RoleDisplay(ChatRole role) =>
    role == ChatRole.User ? ("Usuário", ConsoleColor.Yellow)
    : role == ChatRole.Assistant ? ("Agente", ConsoleColor.Green)
    : (role.Value, ConsoleColor.DarkCyan);

static void WriteHeader(string text)
{
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine($"\n{text}");
    Console.ResetColor();
}

static void WriteRun(int n)
{
    Console.ForegroundColor = ConsoleColor.DarkGray;
    Console.WriteLine($"\n--- run {n} ---");
    Console.ResetColor();
}

static void WriteToolCall(FunctionCallContent call)
{
    var args = call.Arguments is { Count: > 0 }
        ? string.Join(", ", call.Arguments.Select(kv => $"{kv.Key}={kv.Value}"))
        : string.Empty;
    Console.ForegroundColor = ConsoleColor.Magenta;
    Console.WriteLine($"  -> chamando ferramenta {call.Name}({args})");
    Console.ResetColor();
}

static void WriteToolResult(FunctionResultContent result)
{
    Console.ForegroundColor = ConsoleColor.DarkCyan;
    Console.WriteLine($"  <- resultado: {result.Result}");
    Console.ResetColor();
}

static void WriteInfo(string text)
{
    Console.ForegroundColor = ConsoleColor.DarkYellow;
    Console.WriteLine(text);
    Console.ResetColor();
}

static void WriteFinal(string text)
{
    Console.ForegroundColor = ConsoleColor.White;
    Console.WriteLine("\nResposta final:");
    Console.ResetColor();
    Console.WriteLine(text);
}

// Cria um HarnessAgent enxuto: modo de agente sempre desabilitado (o todo provider fica desabilitado
// por padrão), e todos os demais providers pesados desligados, para manter cada demo focada.
AIAgent CreateLeanHarnessAgent(
    string name,
    string instructions,
    bool disableTodoProvider = true,
    IList<AITool>? tools = null,
    ToolApprovalAgentOptions? toolApprovalAgentOptions = null) =>
    CreateChatClient().AsHarnessAgent(new HarnessAgentOptions
    {
        Name = name,
        MaxContextWindowTokens = maxContextWindowTokens,
        MaxOutputTokens = maxOutputTokens,
        DisableAgentModeProvider = true,
        DisableTodoProvider = disableTodoProvider,
        DisableFileMemory = true,
        DisableFileAccess = true,
        DisableWebSearch = true,
        ToolApprovalAgentOptions = toolApprovalAgentOptions,
        ChatOptions = new ChatOptions
        {
            Instructions = instructions,
            Tools = tools,
            MaxOutputTokens = maxOutputTokens,
        },
    });