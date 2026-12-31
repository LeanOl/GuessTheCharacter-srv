using GuessTheCharacter.Application.Abstractions.Ai;
using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Application.Abstractions.Security;
using GuessTheCharacter.Application.Abstractions.System;
using GuessTheCharacter.Application.Contracts;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Domain.Enums;
using GuessTheCharacter.Domain.Exceptions;
using GuessTheCharacter.Domain.Policies;

namespace GuessTheCharacter.Application.Services;

public sealed class GameService
{
    private readonly ICharacterRepository _characterRepository;
    private readonly IGameSessionRepository _sessionRepository;
    private readonly IUserRepository _userRepository;
    private readonly ICharacterOracle _characterOracle;
    private readonly QuestionSanitizer _questionSanitizer;
    private readonly IRateLimiter _rateLimiter;
    private readonly IRandomCharacterSelector _characterSelector;
    private readonly IClock _clock;

    public GameService(
        ICharacterRepository characterRepository,
        IGameSessionRepository sessionRepository,
        IUserRepository userRepository,
        ICharacterOracle characterOracle,
        QuestionSanitizer questionSanitizer,
        IRateLimiter rateLimiter,
        IRandomCharacterSelector characterSelector,
        IClock clock)
    {
        _characterRepository = characterRepository;
        _sessionRepository = sessionRepository;
        _userRepository = userRepository;
        _characterOracle = characterOracle;
        _questionSanitizer = questionSanitizer;
        _rateLimiter = rateLimiter;
        _characterSelector = characterSelector;
        _clock = clock;
    }

    public async Task<IReadOnlyList<CharacterSummaryDto>> GetRosterAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<CharacterIndexEntry> characters = await _characterRepository.GetIndexAsync(cancellationToken);
        return characters
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Franchise, StringComparer.OrdinalIgnoreCase)
            .Select(c => new CharacterSummaryDto(c.Id, c.Name, c.Aliases, c.Franchise, c.Medium))
            .ToArray();
    }

    public async Task<IReadOnlyList<CategorySummaryDto>> GetCategoriesAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<CharacterIndexEntry> characters = await _characterRepository.GetIndexAsync(cancellationToken);
        return characters
            .GroupBy(c => c.Medium, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new CategorySummaryDto(g.First().Medium, g.Count()))
            .ToArray();
    }

    public async Task<GameSessionDto> StartSessionAsync(
        string userId,
        StartSessionCommand? command,
        CancellationToken cancellationToken)
    {
        UserAccount user = await RequireUserAsync(userId, cancellationToken);
        IReadOnlyList<CharacterIndexEntry> roster = await _characterRepository.GetIndexAsync(cancellationToken);
        if (roster.Count == 0)
        {
            throw new DomainException(
                DomainErrorCode.CharacterNotFound,
                "Character roster is currently empty.");
        }

        IReadOnlyList<CharacterIndexEntry> candidates = roster;
        string[] resolvedCategories = roster
            .Select(c => c.Medium)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (command?.Categories is not null)
        {
            string[] requested = command.Categories
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (requested.Length == 0)
            {
                throw new DomainException(
                    DomainErrorCode.InvalidInput,
                    "Select at least one media category to start a match.");
            }

            HashSet<string> requestedSet = new(requested, StringComparer.OrdinalIgnoreCase);
            candidates = roster.Where(c => requestedSet.Contains(c.Medium)).ToArray();
            if (candidates.Count == 0)
            {
                throw new DomainException(
                    DomainErrorCode.InvalidInput,
                    "None of the selected categories match available characters.");
            }

            resolvedCategories = candidates
                .Select(c => c.Medium)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        CharacterIndexEntry selectedCharacter = _characterSelector.SelectRandom(candidates);
        DateTimeOffset nowUtc = _clock.UtcNow;

        int? ttlSeconds = user.IsGuest ? GameRules.GuestSessionTimeToLiveSeconds : null;
        GameSession session = GameSession.StartNew(
            id: Guid.NewGuid().ToString("N"),
            userId: user.Id,
            secretCharacterId: selectedCharacter.Id,
            nowUtc: nowUtc,
            timeToLiveSeconds: ttlSeconds,
            includedCategories: resolvedCategories);

        await _sessionRepository.UpsertAsync(session, cancellationToken);

        user.AddUnfinishedSession(session.Id, nowUtc);
        await _userRepository.UpsertAsync(user, cancellationToken);

        return MapSession(session, revealedCharacterName: null, revealedCharacterFranchise: null);
    }

    public async Task<GameSessionDto> GetSessionAsync(
        string userId,
        string sessionId,
        CancellationToken cancellationToken)
    {
        GameSession session = await RequireSessionAsync(userId, sessionId, cancellationToken);
        string? revealedName = null;
        string? revealedFranchise = null;
        if (session.Status != GameStatus.Active)
        {
            CharacterIndexEntry? secretCharacter = await _characterRepository.FindIndexByIdAsync(
                session.SecretCharacterId,
                cancellationToken);
            revealedName = secretCharacter?.Name;
            revealedFranchise = secretCharacter?.Franchise;
        }

        return MapSession(session, revealedName, revealedFranchise);
    }

    public async Task<IReadOnlyList<GameSessionDto>> GetActiveSessionsAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<GameSession> sessions = await _sessionRepository.GetActiveByUserIdAsync(userId, cancellationToken);
        return sessions
            .OrderByDescending(s => s.UpdatedAtUtc)
            .Select(s => MapSession(s, revealedCharacterName: null, revealedCharacterFranchise: null))
            .ToArray();
    }

    public async Task<AskQuestionResultDto> AskQuestionAsync(
        string userId,
        string sessionId,
        AskQuestionCommand command,
        CancellationToken cancellationToken)
    {
        EnforceMessageRateLimit(userId);
        string normalizedLanguage = SupportedLanguages.ResolveAndValidate(command.Language);
        string sanitizedQuestion = _questionSanitizer.SanitizeAndValidate(command.Question);

        GameSession session = await RequireSessionAsync(userId, sessionId, cancellationToken);
        session.EnsureCanAskQuestion();

        CharacterProfile? secretCharacter = await _characterRepository.GetByIdAsync(
            session.SecretCharacterId,
            cancellationToken);
        if (secretCharacter is null)
        {
            throw new DomainException(
                DomainErrorCode.CharacterNotFound,
                "The secret character for this session could not be loaded.");
        }

        string aiAnswer = await _characterOracle.AnswerQuestionAsync(
            secretCharacter,
            sanitizedQuestion,
            normalizedLanguage,
            cancellationToken);

        session.RecordQuestionAnswered(_clock.UtcNow);
        await _sessionRepository.UpsertAsync(session, cancellationToken);

        return new AskQuestionResultDto(
            SessionId: session.Id,
            Question: sanitizedQuestion,
            Answer: aiAnswer,
            Language: normalizedLanguage,
            Phase: session.Phase,
            QuestionCount: session.QuestionCount);
    }

    public async Task<SubmitGuessResultDto> SubmitGuessAsync(
        string userId,
        string sessionId,
        SubmitGuessCommand command,
        CancellationToken cancellationToken)
    {
        EnforceMessageRateLimit(userId);

        if (string.IsNullOrWhiteSpace(command.CharacterName) && string.IsNullOrWhiteSpace(command.CharacterId))
        {
            throw new DomainException(DomainErrorCode.InvalidCharacterGuess, "Select a valid character to guess.");
        }

        GameSession session = await RequireSessionAsync(userId, sessionId, cancellationToken);
        session.EnsureCanGuessOrSkip();

        CharacterIndexEntry? guessedCharacter = !string.IsNullOrWhiteSpace(command.CharacterId)
            ? await _characterRepository.FindIndexByIdAsync(command.CharacterId.Trim(), cancellationToken)
            : await _characterRepository.FindIndexByGuessAsync(
                command.CharacterName,
                session.IncludedCategories,
                cancellationToken);

        if (guessedCharacter is null)
        {
            string displayAttempt = string.IsNullOrWhiteSpace(command.CharacterName)
                ? command.CharacterId ?? string.Empty
                : command.CharacterName.Trim();
            throw new DomainException(
                DomainErrorCode.InvalidCharacterGuess,
                $"'{displayAttempt}' is not a valid character in the roster.");
        }

        CharacterIndexEntry? secretCharacter = await _characterRepository.FindIndexByIdAsync(
            session.SecretCharacterId,
            cancellationToken);
        if (secretCharacter is null)
        {
            throw new DomainException(
                DomainErrorCode.CharacterNotFound,
                "The secret character for this session could not be loaded.");
        }

        DateTimeOffset nowUtc = _clock.UtcNow;
        bool isCorrect = string.Equals(guessedCharacter.Id, secretCharacter.Id, StringComparison.Ordinal);

        if (isCorrect)
        {
            session.RecordWinningGuess(nowUtc);
            await _sessionRepository.UpsertAsync(session, cancellationToken);
            await RemoveUnfinishedSessionFromUserAsync(userId, session.Id, nowUtc, cancellationToken);

            return new SubmitGuessResultDto(
                SessionId: session.Id,
                GuessedCharacterName: guessedCharacter.Name,
                IsCorrect: true,
                Phase: session.Phase,
                Status: session.Status,
                GuessCount: session.GuessCount,
                RevealedCharacterName: secretCharacter.Name,
                RevealedCharacterFranchise: secretCharacter.Franchise);
        }

        session.RecordWrongGuess(nowUtc);
        await _sessionRepository.UpsertAsync(session, cancellationToken);

        return new SubmitGuessResultDto(
            SessionId: session.Id,
            GuessedCharacterName: guessedCharacter.Name,
            IsCorrect: false,
            Phase: session.Phase,
            Status: session.Status,
            GuessCount: session.GuessCount,
            RevealedCharacterName: null,
            RevealedCharacterFranchise: null);
    }

    public async Task<SkipGuessResultDto> SkipGuessAsync(
        string userId,
        string sessionId,
        CancellationToken cancellationToken)
    {
        GameSession session = await RequireSessionAsync(userId, sessionId, cancellationToken);
        session.RecordSkippedGuess(_clock.UtcNow);
        await _sessionRepository.UpsertAsync(session, cancellationToken);

        return new SkipGuessResultDto(session.Id, session.Phase);
    }

    public async Task<GiveUpResultDto> GiveUpAsync(
        string userId,
        string sessionId,
        CancellationToken cancellationToken)
    {
        GameSession session = await RequireSessionAsync(userId, sessionId, cancellationToken);
        DateTimeOffset nowUtc = _clock.UtcNow;
        session.GiveUp(nowUtc);
        await _sessionRepository.UpsertAsync(session, cancellationToken);
        await RemoveUnfinishedSessionFromUserAsync(userId, session.Id, nowUtc, cancellationToken);

        CharacterIndexEntry? secretCharacter = await _characterRepository.FindIndexByIdAsync(
            session.SecretCharacterId,
            cancellationToken);

        return new GiveUpResultDto(
            SessionId: session.Id,
            Phase: session.Phase,
            Status: session.Status,
            RevealedCharacterName: secretCharacter?.Name ?? "Unknown",
            RevealedCharacterFranchise: secretCharacter?.Franchise);
    }

    private void EnforceMessageRateLimit(string userId)
    {
        string bucketKey = string.Equals(userId, GameRules.GuestAccountId, StringComparison.Ordinal)
            ? $"messages:guest:{GameRules.GuestAccountId}"
            : $"messages:user:{userId}";

        RateLimitDecision decision = _rateLimiter.TryAcquire(
            bucketKey,
            GameRules.MaxMessagesPerMinutePerAccount,
            TimeSpan.FromMinutes(1));

        if (!decision.Allowed)
        {
            string scopeMessage = string.Equals(userId, GameRules.GuestAccountId, StringComparison.Ordinal)
                ? "The shared guest account has reached the message limit."
                : "You have reached the 10 messages per minute limit.";

            throw new DomainException(
                DomainErrorCode.RateLimitExceeded,
                $"{scopeMessage} Please wait {decision.RetryAfterSeconds} seconds.");
        }
    }

    private async Task<UserAccount> RequireUserAsync(string userId, CancellationToken cancellationToken)
    {
        UserAccount? user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            throw new DomainException(DomainErrorCode.Unauthorized, "Authenticated user record not found.");
        }

        return user;
    }

    private async Task<GameSession> RequireSessionAsync(
        string userId,
        string sessionId,
        CancellationToken cancellationToken)
    {
        GameSession? session = await _sessionRepository.GetByIdAsync(sessionId, userId, cancellationToken);
        if (session is null)
        {
            throw new DomainException(DomainErrorCode.SessionNotFound, "Game session was not found.");
        }

        return session;
    }

    private async Task RemoveUnfinishedSessionFromUserAsync(
        string userId,
        string sessionId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        UserAccount? user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is not null)
        {
            user.RemoveUnfinishedSession(sessionId, nowUtc);
            await _userRepository.UpsertAsync(user, cancellationToken);
        }
    }

    private static GameSessionDto MapSession(
        GameSession session,
        string? revealedCharacterName,
        string? revealedCharacterFranchise)
    {
        return new GameSessionDto(
            SessionId: session.Id,
            Phase: session.Phase,
            Status: session.Status,
            QuestionCount: session.QuestionCount,
            GuessCount: session.GuessCount,
            InitialGreeting: GameRules.InitialBotGreeting,
            RevealedCharacterName: revealedCharacterName,
            RevealedCharacterFranchise: revealedCharacterFranchise,
            Categories: session.IncludedCategories,
            CreatedAtUtc: session.CreatedAtUtc,
            UpdatedAtUtc: session.UpdatedAtUtc);
    }
}
