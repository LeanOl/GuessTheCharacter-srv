namespace GuessTheCharacter.Domain.Entities;

public sealed class RefreshTokenRecord
{
    public string Id { get; init; } = string.Empty;
    public string UserId { get; init; } = string.Empty;
    public string TokenHash { get; init; } = string.Empty;
    public string FamilyId { get; init; } = string.Empty;
    public bool PersistSession { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset ExpiresAtUtc { get; init; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public string? ReplacedByTokenId { get; private set; }

    public static RefreshTokenRecord Rehydrate(
        string id,
        string userId,
        string tokenHash,
        string familyId,
        bool persistSession,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc,
        DateTimeOffset? revokedAtUtc,
        string? replacedByTokenId)
    {
        return new RefreshTokenRecord
        {
            Id = id,
            UserId = userId,
            TokenHash = tokenHash,
            FamilyId = familyId,
            PersistSession = persistSession,
            CreatedAtUtc = createdAtUtc,
            ExpiresAtUtc = expiresAtUtc,
            RevokedAtUtc = revokedAtUtc,
            ReplacedByTokenId = replacedByTokenId
        };
    }

    public bool IsExpired(DateTimeOffset nowUtc) => nowUtc >= ExpiresAtUtc;
    public bool IsRevoked() => RevokedAtUtc.HasValue;

    public void Revoke(DateTimeOffset nowUtc, string? replacedByTokenId = null)
    {
        RevokedAtUtc = nowUtc;
        ReplacedByTokenId = replacedByTokenId;
    }
}
