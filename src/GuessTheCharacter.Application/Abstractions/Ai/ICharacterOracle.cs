using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Application.Abstractions.Ai;

public interface ICharacterOracle
{
    Task<string> AnswerQuestionAsync(
        CharacterProfile secretCharacter,
        string sanitizedQuestion,
        string normalizedLanguage,
        CancellationToken cancellationToken);
}
