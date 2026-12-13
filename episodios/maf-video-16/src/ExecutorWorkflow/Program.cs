using Microsoft.Agents.AI.Workflows;

var sanitize = new SanitizeTextExecutor();
var sentiment = new SentimentExecutor();
var summary = new SummaryExecutor();

WorkflowBuilder builder = new(sanitize);

builder
    .AddEdge(sanitize, sentiment)
    .AddEdge(sentiment, summary)
    .WithOutputFrom(summary);

var workflow = builder.Build();

await using var run = await InProcessExecution.RunStreamingAsync(
    workflow,
    input: "Hello!!! This product is AMAZING!!! 😍😍"
);

await foreach (var evt in run.WatchStreamAsync())
{
    switch (evt)
    {
        case ExecutorCompletedEvent completed:
            Console.WriteLine($"[{completed.ExecutorId}] -> {completed.Data}");
            break;

        case ExecutorFailedEvent failed:
            Console.WriteLine($"{failed.ExecutorId} failed: {failed.Data}");
            break;

        case WorkflowErrorEvent error:
            Console.WriteLine($"Workflow error: {error.Exception}");
            break;
    }
}

internal sealed class SanitizeTextExecutor() : Executor<string, string>("SanitizeText")
{
    public override ValueTask<string> HandleAsync(
        string input,
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        var cleaned = new string(input
            .Where(c => char.IsLetterOrDigit(c) || char.IsWhiteSpace(c))
            .ToArray());

        return ValueTask.FromResult(cleaned);
    }
}

internal sealed class SentimentExecutor() : Executor<string, string>("SentimentAnalysis")
{
    public override ValueTask<string> HandleAsync(
        string input,
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        var sentiment = input.Contains("AMAZING", StringComparison.OrdinalIgnoreCase)
            ? "Positive 😊"
            : "Neutral 😐";

        return ValueTask.FromResult($"{input} | Sentiment: {sentiment}");
    }
}

internal sealed class SummaryExecutor() : Executor<string, string>("Summary")
{
    public override ValueTask<string> HandleAsync(
        string input,
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        var words = input.Split(' ');
        var summary = string.Join(" ", words.Take(5));

        return ValueTask.FromResult($"Summary: {summary}...");
    }
}