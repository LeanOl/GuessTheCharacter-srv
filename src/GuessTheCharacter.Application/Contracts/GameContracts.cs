using GuessTheCharacter.Domain.Enums;

namespace GuessTheCharacter.Application.Contracts;

public sealed record CharacterSummaryDto(
    string Id,
    string Name,
    IReadOnlyList<string> Aliases,
    string Franchise,
    string Category);

public sealed record CategorySummaryDto(
    string Name,
    int CharacterCount);

public sealed record StartSessionCommand(
    IReadOnlyList<string>? Categories);

public sealed record GameSessionDto(
    string SessionId,
    GamePhase Phase,
    GameStatus Status,
    int QuestionCount,
    int GuessCount,
    string InitialGreeting,
    string? RevealedCharacterName,
    string? RevealedCharacterFranchise,
    IReadOnlyList<string> Categories,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record AskQuestionCommand(string Question, string? Language = null);

public sealed record AskQuestionResultDto(
    string SessionId,
    string Question,
    string Answer,
    string Language,
    GamePhase Phase,
    int QuestionCount);

public sealed record SubmitGuessCommand(string CharacterName, string? CharacterId = null);

public sealed record SubmitGuessResultDto(
    string SessionId,
    string GuessedCharacterName,
    bool IsCorrect,
    GamePhase Phase,
    GameStatus Status,
    int GuessCount,
    string? RevealedCharacterName,
    string? RevealedCharacterFranchise);

public sealed record SkipGuessResultDto(
    string SessionId,
    GamePhase Phase);

public sealed record GiveUpResultDto(
    string SessionId,
    GamePhase Phase,
    GameStatus Status,
    string RevealedCharacterName,
    string? RevealedCharacterFranchise);
