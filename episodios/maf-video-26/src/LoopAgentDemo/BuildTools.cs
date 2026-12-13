using System.ComponentModel;

namespace LoopAgentDemo;

/// <summary>
/// Ferramentas e logs simulados usados pelos quatro demos. Num cenário real, RunBuild chamaria o
/// pipeline de CI de verdade (ex.: acionando um job do Azure Pipelines/GitHub Actions e lendo o
/// resultado); aqui simulamos determinísticamente para manter o exemplo autocontido.
/// </summary>
internal static class BuildTools
{
    private static int _sRunBuildCallCount;

    [Description("Executa o build/testes do projeto e retorna o resultado (sucesso ou log de erro).")]
    public static string RunBuild([Description("Nome do projeto a ser buildado.")] string project)
    {
        // Simula: a primeira chamada falha, chamadas seguintes simulam progresso até sucesso.
        _sRunBuildCallCount++;
        return _sRunBuildCallCount >= 2
            ? $"Build de '{project}' passou. 0 erros, 0 falhas."
            : $"Build de '{project}' falhou. Ver log de erro fornecido anteriormente.";
    }

    [Description("Mescla a correção validada na branch principal (requer aprovação).")]
    public static string MergeFixToMain([Description("Nome do projeto cuja correção será mesclada.")] string project) =>
        $"Correção de '{project}' mesclada na branch principal com sucesso.";

    public const string InitialFailingLog =
        """
        [ERROR] BillingService.cs(142,17): CS0246 O tipo ou nome de namespace 'InvoiceCalculator' não foi encontrado
        [ERROR] Build FAILED. 1 erro.
        """;

    public const string MultiErrorLog =
        """
        [ERROR] BillingService.cs(142,17): CS0246 tipo 'InvoiceCalculator' não encontrado
        [ERROR] TaxModule.cs(58,9): CS0103 o nome 'taxRateCache' não existe no contexto atual
        [ERROR] InvoiceTests.cs(30,5): teste 'CalculatesTaxCorrectly' falhou — assert esperava 120.00, obteve 0.00
        [ERROR] Build FAILED. 3 erros.
        """;

    public const string FlakyTestLog =
        """
        [ERROR] PaymentGatewayTests.cs(88,5): teste 'ProcessesPaymentWithinTimeout' falhou de forma intermitente
        [WARN]  Timeout atual: 500ms. Aumentar para 5000ms faz o teste passar consistentemente.
        [NOTE]  Suspeita: chamada HTTP síncrona bloqueando thread em vez de usar HttpClient assíncrono.
        """;
}