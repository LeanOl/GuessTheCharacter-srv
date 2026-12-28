namespace GuessTheCharacter.Application.Abstractions.Ai;

public sealed record AiCompletionRequest(
    string StaticSystemPrompt,
    string UserMessage,
    int MaxOutputTokens,
    double Temperature,
    string CachePartitionKey);

public sealed record AiCompletionResult(
    string Content,
    int PromptTokens,
    int CachedPromptTokens,
    int CompletionTokens);

public interface IAiCompletionClient
{
    Task<AiCompletionResult> CompleteAsync(AiCompletionRequest request, CancellationToken cancellationToken);
}
