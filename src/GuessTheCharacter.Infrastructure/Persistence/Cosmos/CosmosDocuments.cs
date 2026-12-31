using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Domain.Enums;
using Newtonsoft.Json;

namespace GuessTheCharacter.Infrastructure.Persistence.Cosmos;

internal sealed class CharacterDocument
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("aliases")]
    public List<string> Aliases { get; set; } = new();

    [JsonProperty("franchise")]
    public string Franchise { get; set; } = string.Empty;

    [JsonProperty("medium")]
    public string Medium { get; set; } = string.Empty;

    [JsonProperty("wikiSummary")]
    public string WikiSummary { get; set; } = string.Empty;

    public static CharacterDocument FromDomain(CharacterProfile entity) => new()
    {
        Id = entity.Id,
        Name = entity.Name,
        Aliases = entity.Aliases.ToList(),
        Franchise = entity.Franchise,
        Medium = entity.Medium,
        WikiSummary = entity.WikiSummary
    };

    public CharacterProfile ToDomain() => new()
    {
        Id = Id,
        Name = Name,
        Aliases = Aliases,
        Franchise = Franchise,
        Medium = Medium,
        WikiSummary = WikiSummary
    };
}

internal sealed class CharacterIndexDocument
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("aliases")]
    public List<string> Aliases { get; set; } = new();

    [JsonProperty("franchise")]
    public string Franchise { get; set; } = string.Empty;

    [JsonProperty("medium")]
    public string Medium { get; set; } = string.Empty;

    public CharacterIndexEntry ToDomain() => new()
    {
        Id = Id,
        Name = Name,
        Aliases = Aliases,
        Franchise = Franchise,
        Medium = Medium
    };
}

internal sealed class UserDocument
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("email")]
    public string Email { get; set; } = string.Empty;

    [JsonProperty("username")]
    public string Username { get; set; } = string.Empty;

    [JsonProperty("usernameLower")]
    public string UsernameLower { get; set; } = string.Empty;

    [JsonProperty("isGuest")]
    public bool IsGuest { get; set; }

    [JsonProperty("requiresUsernameSetup")]
    public bool RequiresUsernameSetup { get; set; }

    [JsonProperty("unfinishedSessionIds")]
    public List<string> UnfinishedSessionIds { get; set; } = new();

    [JsonProperty("createdAtUtc")]
    public DateTimeOffset CreatedAtUtc { get; set; }

    [JsonProperty("lastSeenAtUtc")]
    public DateTimeOffset LastSeenAtUtc { get; set; }

    public static UserDocument FromDomain(UserAccount entity) => new()
    {
        Id = entity.Id,
        Email = entity.Email,
        Username = entity.Username,
        UsernameLower = entity.Username.ToLowerInvariant(),
        IsGuest = entity.IsGuest,
        RequiresUsernameSetup = entity.RequiresUsernameSetup,
        UnfinishedSessionIds = entity.UnfinishedSessionIds.ToList(),
        CreatedAtUtc = entity.CreatedAtUtc,
        LastSeenAtUtc = entity.LastSeenAtUtc
    };

    public UserAccount ToDomain() => UserAccount.Rehydrate(
        Id,
        Email,
        Username,
        IsGuest,
        RequiresUsernameSetup,
        UnfinishedSessionIds,
        CreatedAtUtc,
        LastSeenAtUtc);
}

internal sealed class GameSessionDocument
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("userId")]
    public string UserId { get; set; } = string.Empty;

    [JsonProperty("secretCharacterId")]
    public string SecretCharacterId { get; set; } = string.Empty;

    [JsonProperty("includedCategories")]
    public List<string> IncludedCategories { get; set; } = new();

    [JsonProperty("phase")]
    public GamePhase Phase { get; set; }

    [JsonProperty("status")]
    public GameStatus Status { get; set; }

    [JsonProperty("questionCount")]
    public int QuestionCount { get; set; }

    [JsonProperty("guessCount")]
    public int GuessCount { get; set; }

    [JsonProperty("createdAtUtc")]
    public DateTimeOffset CreatedAtUtc { get; set; }

    [JsonProperty("updatedAtUtc")]
    public DateTimeOffset UpdatedAtUtc { get; set; }

    [JsonProperty("ttl", NullValueHandling = NullValueHandling.Ignore)]
    public int? Ttl { get; set; }

    public static GameSessionDocument FromDomain(GameSession entity) => new()
    {
        Id = entity.Id,
        UserId = entity.UserId,
        SecretCharacterId = entity.SecretCharacterId,
        IncludedCategories = entity.IncludedCategories.ToList(),
        Phase = entity.Phase,
        Status = entity.Status,
        QuestionCount = entity.QuestionCount,
        GuessCount = entity.GuessCount,
        CreatedAtUtc = entity.CreatedAtUtc,
        UpdatedAtUtc = entity.UpdatedAtUtc,
        Ttl = entity.TimeToLiveSeconds
    };

    public GameSession ToDomain() => GameSession.Rehydrate(
        Id,
        UserId,
        SecretCharacterId,
        Phase,
        Status,
        QuestionCount,
        GuessCount,
        CreatedAtUtc,
        UpdatedAtUtc,
        Ttl,
        IncludedCategories);
}

internal sealed class OtpChallengeDocument
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("partitionKey")]
    public string PartitionKey { get; set; } = string.Empty;

    [JsonProperty("documentType")]
    public string DocumentType { get; set; } = "otp";

    [JsonProperty("email")]
    public string Email { get; set; } = string.Empty;

    [JsonProperty("codeHash")]
    public string CodeHash { get; set; } = string.Empty;

    [JsonProperty("failedAttempts")]
    public int FailedAttempts { get; set; }

    [JsonProperty("maxAttempts")]
    public int MaxAttempts { get; set; }

    [JsonProperty("createdAtUtc")]
    public DateTimeOffset CreatedAtUtc { get; set; }

    [JsonProperty("expiresAtUtc")]
    public DateTimeOffset ExpiresAtUtc { get; set; }

    [JsonProperty("consumedAtUtc")]
    public DateTimeOffset? ConsumedAtUtc { get; set; }

    [JsonProperty("ttl")]
    public int Ttl { get; set; }

    public static OtpChallengeDocument FromDomain(OtpChallenge entity)
    {
        int ttlSeconds = Math.Max(60, (int)Math.Ceiling((entity.ExpiresAtUtc - DateTimeOffset.UtcNow).TotalSeconds) + 300);
        return new OtpChallengeDocument
        {
            Id = entity.Id,
            PartitionKey = $"otp:{entity.Email}",
            DocumentType = "otp",
            Email = entity.Email,
            CodeHash = entity.CodeHash,
            FailedAttempts = entity.FailedAttempts,
            MaxAttempts = entity.MaxAttempts,
            CreatedAtUtc = entity.CreatedAtUtc,
            ExpiresAtUtc = entity.ExpiresAtUtc,
            ConsumedAtUtc = entity.ConsumedAtUtc,
            Ttl = ttlSeconds
        };
    }

    public OtpChallenge ToDomain() => OtpChallenge.Rehydrate(
        Id,
        Email,
        CodeHash,
        FailedAttempts,
        MaxAttempts,
        CreatedAtUtc,
        ExpiresAtUtc,
        ConsumedAtUtc);
}

internal sealed class RefreshTokenDocument
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("partitionKey")]
    public string PartitionKey { get; set; } = string.Empty;

    [JsonProperty("documentType")]
    public string DocumentType { get; set; } = "refresh";

    [JsonProperty("userId")]
    public string UserId { get; set; } = string.Empty;

    [JsonProperty("tokenHash")]
    public string TokenHash { get; set; } = string.Empty;

    [JsonProperty("familyId")]
    public string FamilyId { get; set; } = string.Empty;

    [JsonProperty("persistSession")]
    public bool PersistSession { get; set; }

    [JsonProperty("createdAtUtc")]
    public DateTimeOffset CreatedAtUtc { get; set; }

    [JsonProperty("expiresAtUtc")]
    public DateTimeOffset ExpiresAtUtc { get; set; }

    [JsonProperty("revokedAtUtc")]
    public DateTimeOffset? RevokedAtUtc { get; set; }

    [JsonProperty("replacedByTokenId")]
    public string? ReplacedByTokenId { get; set; }

    [JsonProperty("ttl")]
    public int Ttl { get; set; }

    public static RefreshTokenDocument FromDomain(RefreshTokenRecord entity)
    {
        int ttlSeconds = Math.Max(3600, (int)Math.Ceiling((entity.ExpiresAtUtc - DateTimeOffset.UtcNow).TotalSeconds) + 3600);
        return new RefreshTokenDocument
        {
            Id = entity.Id,
            PartitionKey = $"refresh:{entity.FamilyId}",
            DocumentType = "refresh",
            UserId = entity.UserId,
            TokenHash = entity.TokenHash,
            FamilyId = entity.FamilyId,
            PersistSession = entity.PersistSession,
            CreatedAtUtc = entity.CreatedAtUtc,
            ExpiresAtUtc = entity.ExpiresAtUtc,
            RevokedAtUtc = entity.RevokedAtUtc,
            ReplacedByTokenId = entity.ReplacedByTokenId,
            Ttl = ttlSeconds
        };
    }

    public RefreshTokenRecord ToDomain() => RefreshTokenRecord.Rehydrate(
        Id,
        UserId,
        TokenHash,
        FamilyId,
        PersistSession,
        CreatedAtUtc,
        ExpiresAtUtc,
        RevokedAtUtc,
        ReplacedByTokenId);
}
