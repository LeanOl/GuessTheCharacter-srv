using GuessTheCharacter.Domain.Enums;
using GuessTheCharacter.Domain.Exceptions;

namespace GuessTheCharacter.Domain.Entities;

public sealed class GameSession
{
    public string Id { get; init; } = string.Empty;
    public string UserId { get; init; } = string.Empty;
    public string SecretCharacterId { get; init; } = string.Empty;
    public IReadOnlyList<string> IncludedCategories { get; init; } = Array.Empty<string>();
    public GamePhase Phase { get; private set; }
    public GameStatus Status { get; private set; }
    public int QuestionCount { get; private set; }
    public int GuessCount { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public int? TimeToLiveSeconds { get; init; }

    public static GameSession StartNew(
        string id,
        string userId,
        string secretCharacterId,
        DateTimeOffset nowUtc,
        int? timeToLiveSeconds = null,
        IReadOnlyList<string>? includedCategories = null)
    {
        return new GameSession
        {
            Id = id,
            UserId = userId,
            SecretCharacterId = secretCharacterId,
            IncludedCategories = includedCategories?.ToArray() ?? Array.Empty<string>(),
            Phase = GamePhase.AwaitingQuestion,
            Status = GameStatus.Active,
            QuestionCount = 0,
            GuessCount = 0,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc,
            TimeToLiveSeconds = timeToLiveSeconds
        };
    }

    public static GameSession Rehydrate(
        string id,
        string userId,
        string secretCharacterId,
        GamePhase phase,
        GameStatus status,
        int questionCount,
        int guessCount,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        int? timeToLiveSeconds,
        IEnumerable<string>? includedCategories = null)
    {
        return new GameSession
        {
            Id = id,
            UserId = userId,
            SecretCharacterId = secretCharacterId,
            IncludedCategories = includedCategories?.ToArray() ?? Array.Empty<string>(),
            Phase = phase,
            Status = status,
            QuestionCount = questionCount,
            GuessCount = guessCount,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = updatedAtUtc,
            TimeToLiveSeconds = timeToLiveSeconds
        };
    }

    public void EnsureCanAskQuestion()
    {
        EnsureActive();
        if (Phase != GamePhase.AwaitingQuestion)
        {
            throw new DomainException(
                DomainErrorCode.InvalidGamePhase,
                "Submit a character guess or skip guessing before asking another question.");
        }
    }

    public void RecordQuestionAnswered(DateTimeOffset nowUtc)
    {
        EnsureCanAskQuestion();
        QuestionCount++;
        Phase = GamePhase.AwaitingGuess;
        UpdatedAtUtc = nowUtc;
    }

    public void EnsureCanGuessOrSkip()
    {
        EnsureActive();
        if (Phase != GamePhase.AwaitingGuess)
        {
            throw new DomainException(
                DomainErrorCode.InvalidGamePhase,
                "Ask a question before submitting or skipping a guess.");
        }
    }

    public void RecordWrongGuess(DateTimeOffset nowUtc)
    {
        EnsureCanGuessOrSkip();
        GuessCount++;
        Phase = GamePhase.AwaitingQuestion;
        UpdatedAtUtc = nowUtc;
    }

    public void RecordSkippedGuess(DateTimeOffset nowUtc)
    {
        EnsureCanGuessOrSkip();
        Phase = GamePhase.AwaitingQuestion;
        UpdatedAtUtc = nowUtc;
    }

    public void RecordWinningGuess(DateTimeOffset nowUtc)
    {
        EnsureCanGuessOrSkip();
        GuessCount++;
        Phase = GamePhase.Completed;
        Status = GameStatus.Won;
        UpdatedAtUtc = nowUtc;
    }

    public void GiveUp(DateTimeOffset nowUtc)
    {
        EnsureActive();
        Phase = GamePhase.Completed;
        Status = GameStatus.GivenUp;
        UpdatedAtUtc = nowUtc;
    }

    private void EnsureActive()
    {
        if (Status != GameStatus.Active)
        {
            throw new DomainException(
                DomainErrorCode.SessionAlreadyEnded,
                "This game session has already ended.");
        }
    }
}
