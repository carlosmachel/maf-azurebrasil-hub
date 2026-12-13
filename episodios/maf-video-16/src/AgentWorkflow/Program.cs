using Azure.AI.OpenAI;
using Azure.Identity;
using dotenv.net;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

DotEnv.Load();

var endpoint = Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT")
               ?? throw new InvalidOperationException("AZURE_OPENAI_ENDPOINT não configurado.");
var deployment = Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME") ?? "gpt-4o-mini";

var chatClient = new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
                     .GetChatClient(deployment)
                     .AsIChatClient();

// ── Criação dos agentes IA
var sentimentAgent = new ChatClientAgent(
    chatClient,
    """
    Você é um analista especializado em classificação de feedback de clientes.
    Você receberá um feedback de cliente e deve:
    
    1. Analisar o sentimento: POSITIVO 😊, NEGATIVO 😠 ou NEUTRO 😐
    2. Identificar a categoria: Logística, Qualidade do Produto, Atendimento ou Geral
    3. Extrair palavras-chave e tom
    
    Responda EXATAMENTE neste formato estruturado:
    
    === FEEDBACK DO CLIENTE (Análise IA) ===
    Texto original: [feedback original aqui]
    
    📊 Análise de IA:
    - Sentimento detectado : [POSITIVO/NEGATIVO/NEUTRO com emoji]
    - Categoria             : [categoria identificada]
    - Palavras-chave        : [liste as principais palavras e expressões]
    - Tom da mensagem       : [descreva o tom em 1-2 palavras]
    
    Por favor, redija uma resposta apropriada para este feedback.
    """);

var draftAgent  = new ChatClientAgent(
    chatClient,
    """
    Você é um especialista em atendimento ao cliente.
    Receberá um feedback de cliente já analisado com sentimento e categoria.
    Redija uma resposta empática, profissional e personalizada em português.
    Seja conciso (máximo 3 parágrafos).
    """);

var reviewAgent = new ChatClientAgent(
    chatClient,
    """
    Você é um revisor de qualidade de comunicações com clientes.
    Receberá uma resposta redigida para um feedback de cliente.
    Avalie se a resposta é empática, clara e resolve a situação.
    Se estiver boa, responda: ✅ APROVADO seguido da resposta final.
    Se precisar de ajuste, responda: ⚠️ REVISADO seguido da versão corrigida.
    """);

// ── Montagem do workflow
//
//   [Feedback do cliente]
//         │
//   SentimentAgent         ← IA: classifica sentimento e categoria
//         │
//   DraftAgent             ← IA: redige resposta
//         │
//   ReviewAgent            ← IA: revisa e aprova
//
var workflow = new WorkflowBuilder(sentimentAgent)
    .AddEdge(sentimentAgent, draftAgent)
    .AddEdge(draftAgent, reviewAgent)
    .WithOutputFrom(reviewAgent)
    .Build();

// ── Feedback de exemplo
const string customerFeedback =
    "Estou muito insatisfeito! Meu pedido chegou com 5 dias de atraso " +
    "e o produto veio danificado. Isso é inadmissível!";

Console.WriteLine("═══════════════════════════════════════════════");
Console.WriteLine("  Pipeline de Análise de Feedback de Clientes");
Console.WriteLine("═══════════════════════════════════════════════");
Console.WriteLine($"\n📨 Feedback recebido:\n   \"{customerFeedback}\"\n");

// ── Execução em streaming ────────────────────────────────────────────
await using StreamingRun run = await InProcessExecution.RunStreamingAsync(
    workflow,
    new ChatMessage(ChatRole.User, customerFeedback));

// TurnToken dispara o processamento dos AIAgents
await run.TrySendMessageAsync(new TurnToken(emitEvents: true));

await foreach (WorkflowEvent evt in run.WatchStreamAsync())
{
    switch (evt)
    {
        case AgentResponseUpdateEvent agentUpdate:
            // Streaming de resposta dos AIAgents (token a token)
            Console.Write(agentUpdate.Data);
            break;

        case WorkflowErrorEvent error:
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Error.WriteLine(error.Exception?.ToString() ?? "Erro desconhecido no workflow.");
            Console.ResetColor();
            break;
    }
}

Console.WriteLine("\n\n✅ Pipeline concluído.");
