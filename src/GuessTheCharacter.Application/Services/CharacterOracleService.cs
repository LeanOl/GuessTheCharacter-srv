using GuessTheCharacter.Application.Abstractions.Ai;
using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Application.Services;

public sealed class CharacterOracleService : ICharacterOracle
{
    private readonly IAiCompletionClient _aiCompletionClient;
    private readonly AiPromptBuilder _promptBuilder;
    private readonly AiResponseGuard _responseGuard;

    public CharacterOracleService(
        IAiCompletionClient aiCompletionClient,
        AiPromptBuilder promptBuilder,
        AiResponseGuard responseGuard)
    {
        _aiCompletionClient = aiCompletionClient;
        _promptBuilder = promptBuilder;
        _responseGuard = responseGuard;
    }

    public async Task<string> AnswerQuestionAsync(
        CharacterProfile secretCharacter,
        string sanitizedQuestion,
        string normalizedLanguage,
        CancellationToken cancellationToken)
    {
        AiCompletionRequest request = new(
            StaticSystemPrompt: _promptBuilder.BuildCacheableSystemPrompt(secretCharacter),
            UserMessage: _promptBuilder.WrapUntrustedPlayerQuestion(sanitizedQuestion, normalizedLanguage),
            MaxOutputTokens: 64,
            Temperature: 0.1,
            CachePartitionKey: secretCharacter.Id);

        AiCompletionResult completion = await _aiCompletionClient.CompleteAsync(request, cancellationToken);
        return _responseGuard.EnforceSafeOutput(completion.Content, secretCharacter, normalizedLanguage);
    }
}
