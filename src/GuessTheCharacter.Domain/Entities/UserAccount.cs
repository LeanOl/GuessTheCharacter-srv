using GuessTheCharacter.Domain.Exceptions;
using GuessTheCharacter.Domain.Policies;

namespace GuessTheCharacter.Domain.Entities;

public sealed class UserAccount
{
    public string Id { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Username { get; private set; } = string.Empty;
    public bool IsGuest { get; init; }
    public bool RequiresUsernameSetup { get; private set; }
    public List<string> UnfinishedSessionIds { get; init; } = new();
    public DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset LastSeenAtUtc { get; private set; }

    public static UserAccount CreateNew(string id, string normalizedEmail, string defaultUsername, DateTimeOffset nowUtc)
    {
        return new UserAccount
        {
            Id = id,
            Email = normalizedEmail,
            Username = defaultUsername,
            IsGuest = false,
            RequiresUsernameSetup = true,
            UnfinishedSessionIds = new List<string>(),
            CreatedAtUtc = nowUtc,
            LastSeenAtUtc = nowUtc
        };
    }

    public static UserAccount CreateSharedGuest(DateTimeOffset nowUtc)
    {
        return new UserAccount
        {
            Id = GameRules.GuestAccountId,
            Email = GameRules.GuestEmail,
            Username = GameRules.GuestUsername,
            IsGuest = true,
            RequiresUsernameSetup = false,
            UnfinishedSessionIds = new List<string>(),
            CreatedAtUtc = nowUtc,
            LastSeenAtUtc = nowUtc
        };
    }

    public static UserAccount Rehydrate(
        string id,
        string email,
        string username,
        bool isGuest,
        bool requiresUsernameSetup,
        IEnumerable<string> unfinishedSessionIds,
        DateTimeOffset createdAtUtc,
        DateTimeOffset lastSeenAtUtc)
    {
        return new UserAccount
        {
            Id = id,
            Email = email,
            Username = username,
            IsGuest = isGuest,
            RequiresUsernameSetup = requiresUsernameSetup,
            UnfinishedSessionIds = unfinishedSessionIds.ToList(),
            CreatedAtUtc = createdAtUtc,
            LastSeenAtUtc = lastSeenAtUtc
        };
    }

    public void Touch(DateTimeOffset nowUtc)
    {
        LastSeenAtUtc = nowUtc;
    }

    public void SetUsername(string username, DateTimeOffset nowUtc)
    {
        string trimmed = username.Trim();
        if (trimmed.Length < GameRules.MinUsernameLength || trimmed.Length > GameRules.MaxUsernameLength)
        {
            throw new DomainException(
                DomainErrorCode.InvalidInput,
                $"Username must be between {GameRules.MinUsernameLength} and {GameRules.MaxUsernameLength} characters.");
        }

        Username = trimmed;
        RequiresUsernameSetup = false;
        LastSeenAtUtc = nowUtc;
    }

    public void AddUnfinishedSession(string sessionId, DateTimeOffset nowUtc)
    {
        if (!UnfinishedSessionIds.Contains(sessionId, StringComparer.Ordinal))
        {
            UnfinishedSessionIds.Add(sessionId);
        }

        if (IsGuest && UnfinishedSessionIds.Count > 50)
        {
            UnfinishedSessionIds.RemoveRange(0, UnfinishedSessionIds.Count - 50);
        }

        LastSeenAtUtc = nowUtc;
    }

    public void RemoveUnfinishedSession(string sessionId, DateTimeOffset nowUtc)
    {
        UnfinishedSessionIds.RemoveAll(id => string.Equals(id, sessionId, StringComparison.Ordinal));
        LastSeenAtUtc = nowUtc;
    }
}
