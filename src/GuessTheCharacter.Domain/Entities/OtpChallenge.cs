namespace GuessTheCharacter.Domain.Entities;

public sealed class OtpChallenge
{
    public string Id { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string CodeHash { get; init; } = string.Empty;
    public int FailedAttempts { get; private set; }
    public int MaxAttempts { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset ExpiresAtUtc { get; init; }
    public DateTimeOffset? ConsumedAtUtc { get; private set; }

    public static OtpChallenge Rehydrate(
        string id,
        string email,
        string codeHash,
        int failedAttempts,
        int maxAttempts,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc,
        DateTimeOffset? consumedAtUtc)
    {
        return new OtpChallenge
        {
            Id = id,
            Email = email,
            CodeHash = codeHash,
            FailedAttempts = failedAttempts,
            MaxAttempts = maxAttempts,
            CreatedAtUtc = createdAtUtc,
            ExpiresAtUtc = expiresAtUtc,
            ConsumedAtUtc = consumedAtUtc
        };
    }

    public bool IsExpired(DateTimeOffset nowUtc) => nowUtc >= ExpiresAtUtc;
    public bool IsLockedOut() => FailedAttempts >= MaxAttempts;
    public bool IsConsumed() => ConsumedAtUtc.HasValue;

    public void RecordFailedAttempt()
    {
        FailedAttempts++;
    }

    public void MarkConsumed(DateTimeOffset nowUtc)
    {
        ConsumedAtUtc = nowUtc;
    }
}
