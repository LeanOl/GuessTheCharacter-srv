namespace GuessTheCharacter.Application.Contracts;

public sealed record RequestOtpCommand(string Email, string ClientIp);

public sealed record VerifyOtpCommand(string Email, string Code, bool RemainSignedIn);

public sealed record UpdateUsernameCommand(string Username);

public sealed record AuthenticatedUserDto(
    string Id,
    string Username,
    string? Email,
    bool IsGuest,
    bool RequiresUsernameSetup,
    IReadOnlyList<string> UnfinishedSessionIds);

public sealed record IssuedSessionTokens(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAtUtc,
    bool PersistSession,
    AuthenticatedUserDto User);
