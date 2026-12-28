using System.Net.Mail;
using System.Text.RegularExpressions;
using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Application.Abstractions.Security;
using GuessTheCharacter.Application.Abstractions.System;
using GuessTheCharacter.Application.Contracts;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Domain.Exceptions;
using GuessTheCharacter.Domain.Policies;

namespace GuessTheCharacter.Application.Services;

public sealed partial class AuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IOtpChallengeRepository _otpChallengeRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IEmailSender _emailSender;
    private readonly ITokenService _tokenService;
    private readonly IRateLimiter _rateLimiter;
    private readonly IClock _clock;

    public AuthService(
        IUserRepository userRepository,
        IOtpChallengeRepository otpChallengeRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IEmailSender emailSender,
        ITokenService tokenService,
        IRateLimiter rateLimiter,
        IClock clock)
    {
        _userRepository = userRepository;
        _otpChallengeRepository = otpChallengeRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _emailSender = emailSender;
        _tokenService = tokenService;
        _rateLimiter = rateLimiter;
        _clock = clock;
    }

    public async Task RequestOtpAsync(RequestOtpCommand command, CancellationToken cancellationToken)
    {
        string normalizedEmail = NormalizeAndValidateEmail(command.Email);
        TimeSpan otpWindow = TimeSpan.FromMinutes(GameRules.OtpRequestWindowMinutes);

        RateLimitDecision emailLimit = _rateLimiter.TryAcquire(
            $"otp:email:{normalizedEmail}",
            GameRules.MaxOtpRequestsPerWindow,
            otpWindow);
        if (!emailLimit.Allowed)
        {
            throw new DomainException(
                DomainErrorCode.RateLimitExceeded,
                $"Too many login codes requested for this email. Try again in {emailLimit.RetryAfterSeconds} seconds.");
        }

        string ipKey = string.IsNullOrWhiteSpace(command.ClientIp) ? "unknown" : command.ClientIp.Trim();
        RateLimitDecision ipLimit = _rateLimiter.TryAcquire(
            $"otp:ip:{ipKey}",
            GameRules.MaxOtpRequestsPerWindow * 2,
            otpWindow);
        if (!ipLimit.Allowed)
        {
            throw new DomainException(
                DomainErrorCode.RateLimitExceeded,
                $"Too many login code requests from this address. Try again in {ipLimit.RetryAfterSeconds} seconds.");
        }

        DateTimeOffset nowUtc = _clock.UtcNow;
        string code = _tokenService.GenerateNumericOtp(GameRules.OtpCodeLength);
        string codeHash = _tokenService.ComputeSha256Hash($"{normalizedEmail}:{code}");

        OtpChallenge challenge = OtpChallenge.Rehydrate(
            id: Guid.NewGuid().ToString("N"),
            email: normalizedEmail,
            codeHash: codeHash,
            failedAttempts: 0,
            maxAttempts: GameRules.OtpMaxFailedAttempts,
            createdAtUtc: nowUtc,
            expiresAtUtc: nowUtc.AddMinutes(GameRules.OtpExpiryMinutes),
            consumedAtUtc: null);

        await _otpChallengeRepository.UpsertAsync(challenge, cancellationToken);
        await _emailSender.SendOtpEmailAsync(normalizedEmail, code, GameRules.OtpExpiryMinutes, cancellationToken);
    }

    public async Task<IssuedSessionTokens> VerifyOtpAsync(VerifyOtpCommand command, CancellationToken cancellationToken)
    {
        string normalizedEmail = NormalizeAndValidateEmail(command.Email);
        string trimmedCode = (command.Code ?? string.Empty).Trim();
        if (trimmedCode.Length != GameRules.OtpCodeLength || !trimmedCode.All(char.IsDigit))
        {
            throw new DomainException(DomainErrorCode.OtpInvalid, "Enter the 6-digit code sent to your email.");
        }

        OtpChallenge? challenge = await _otpChallengeRepository.GetLatestByEmailAsync(normalizedEmail, cancellationToken);
        DateTimeOffset nowUtc = _clock.UtcNow;

        if (challenge is null || challenge.IsConsumed())
        {
            throw new DomainException(DomainErrorCode.OtpInvalid, "No active login code found. Request a new code.");
        }

        if (challenge.IsExpired(nowUtc))
        {
            throw new DomainException(DomainErrorCode.OtpExpired, "This login code has expired. Request a new code.");
        }

        if (challenge.IsLockedOut())
        {
            throw new DomainException(DomainErrorCode.OtpLockedOut, "Too many failed attempts. Request a new login code.");
        }

        string candidateHash = _tokenService.ComputeSha256Hash($"{normalizedEmail}:{trimmedCode}");
        if (!CryptographicEquals(candidateHash, challenge.CodeHash))
        {
            challenge.RecordFailedAttempt();
            await _otpChallengeRepository.UpsertAsync(challenge, cancellationToken);
            throw new DomainException(DomainErrorCode.OtpInvalid, "Incorrect login code.");
        }

        challenge.MarkConsumed(nowUtc);
        await _otpChallengeRepository.UpsertAsync(challenge, cancellationToken);

        UserAccount? user = await _userRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        if (user is null)
        {
            string defaultUsername = await BuildUniqueDefaultUsernameAsync(normalizedEmail, cancellationToken);
            user = UserAccount.CreateNew(Guid.NewGuid().ToString("N"), normalizedEmail, defaultUsername, nowUtc);
            await _userRepository.UpsertAsync(user, cancellationToken);
        }
        else
        {
            user.Touch(nowUtc);
            await _userRepository.UpsertAsync(user, cancellationToken);
        }

        return await IssueTokenPairAsync(user, command.RemainSignedIn, existingFamilyId: null, cancellationToken);
    }

    public async Task<IssuedSessionTokens> StartGuestSessionAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset nowUtc = _clock.UtcNow;
        UserAccount? guestUser = await _userRepository.GetByIdAsync(GameRules.GuestAccountId, cancellationToken);
        if (guestUser is null)
        {
            guestUser = UserAccount.CreateSharedGuest(nowUtc);
            await _userRepository.UpsertAsync(guestUser, cancellationToken);
        }

        return await IssueTokenPairAsync(guestUser, persistSession: false, existingFamilyId: null, cancellationToken);
    }

    public async Task<IssuedSessionTokens> RefreshAsync(string? rawRefreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            throw new DomainException(DomainErrorCode.Unauthorized, "Missing refresh token.");
        }

        DateTimeOffset nowUtc = _clock.UtcNow;
        string tokenHash = _tokenService.ComputeSha256Hash(rawRefreshToken);
        RefreshTokenRecord? existing = await _refreshTokenRepository.GetByTokenHashAsync(tokenHash, cancellationToken);

        if (existing is null)
        {
            throw new DomainException(DomainErrorCode.Unauthorized, "Invalid refresh token.");
        }

        if (existing.IsRevoked())
        {
            await _refreshTokenRepository.RevokeFamilyAsync(existing.FamilyId, nowUtc, cancellationToken);
            throw new DomainException(DomainErrorCode.Unauthorized, "Session token was reused and has been revoked.");
        }

        if (existing.IsExpired(nowUtc))
        {
            throw new DomainException(DomainErrorCode.Unauthorized, "Session expired. Please sign in again.");
        }

        UserAccount? user = await _userRepository.GetByIdAsync(existing.UserId, cancellationToken);
        if (user is null)
        {
            throw new DomainException(DomainErrorCode.Unauthorized, "Account no longer exists.");
        }

        IssuedSessionTokens rotated = await IssueTokenPairAsync(
            user,
            existing.PersistSession,
            existing.FamilyId,
            cancellationToken);

        string replacementHash = _tokenService.ComputeSha256Hash(rotated.RefreshToken);
        existing.Revoke(nowUtc, replacementHash);
        await _refreshTokenRepository.UpsertAsync(existing, cancellationToken);

        return rotated;
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return;
        }

        string tokenHash = _tokenService.ComputeSha256Hash(rawRefreshToken);
        RefreshTokenRecord? existing = await _refreshTokenRepository.GetByTokenHashAsync(tokenHash, cancellationToken);
        if (existing is not null)
        {
            await _refreshTokenRepository.RevokeFamilyAsync(existing.FamilyId, _clock.UtcNow, cancellationToken);
        }
    }

    public async Task<AuthenticatedUserDto> GetCurrentUserAsync(string userId, CancellationToken cancellationToken)
    {
        UserAccount? user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            throw new DomainException(DomainErrorCode.Unauthorized, "User not found.");
        }

        return MapUser(user);
    }

    public async Task<AuthenticatedUserDto> UpdateUsernameAsync(
        string userId,
        UpdateUsernameCommand command,
        CancellationToken cancellationToken)
    {
        UserAccount? user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            throw new DomainException(DomainErrorCode.Unauthorized, "User not found.");
        }

        if (user.IsGuest)
        {
            throw new DomainException(DomainErrorCode.Forbidden, "Guest accounts cannot change username.");
        }

        string cleaned = (command.Username ?? string.Empty).Trim();
        if (!UsernameRegex().IsMatch(cleaned))
        {
            throw new DomainException(
                DomainErrorCode.InvalidInput,
                "Username may only contain letters, numbers, underscores, and hyphens (3-24 characters).");
        }

        UserAccount? existingWithSameName = await _userRepository.GetByUsernameAsync(cleaned, cancellationToken);
        if (existingWithSameName is not null && !string.Equals(existingWithSameName.Id, user.Id, StringComparison.Ordinal))
        {
            throw new DomainException(DomainErrorCode.UsernameTaken, "That username is already taken.");
        }

        user.SetUsername(cleaned, _clock.UtcNow);
        await _userRepository.UpsertAsync(user, cancellationToken);
        return MapUser(user);
    }

    private async Task<IssuedSessionTokens> IssueTokenPairAsync(
        UserAccount user,
        bool persistSession,
        string? existingFamilyId,
        CancellationToken cancellationToken)
    {
        DateTimeOffset nowUtc = _clock.UtcNow;
        string accessToken = _tokenService.GenerateAccessToken(user, nowUtc);
        DateTimeOffset accessExpiry = nowUtc.AddMinutes(GameRules.AccessTokenLifetimeMinutes);

        string rawRefreshToken = _tokenService.GenerateOpaqueToken();
        string refreshHash = _tokenService.ComputeSha256Hash(rawRefreshToken);
        DateTimeOffset refreshExpiry = persistSession && !user.IsGuest
            ? nowUtc.AddDays(GameRules.PersistentSessionDays)
            : nowUtc.AddHours(GameRules.NonPersistentSessionHours);

        RefreshTokenRecord record = RefreshTokenRecord.Rehydrate(
            id: Guid.NewGuid().ToString("N"),
            userId: user.Id,
            tokenHash: refreshHash,
            familyId: existingFamilyId ?? Guid.NewGuid().ToString("N"),
            persistSession: persistSession && !user.IsGuest,
            createdAtUtc: nowUtc,
            expiresAtUtc: refreshExpiry,
            revokedAtUtc: null,
            replacedByTokenId: null);

        await _refreshTokenRepository.UpsertAsync(record, cancellationToken);

        return new IssuedSessionTokens(
            AccessToken: accessToken,
            AccessTokenExpiresAtUtc: accessExpiry,
            RefreshToken: rawRefreshToken,
            RefreshTokenExpiresAtUtc: refreshExpiry,
            PersistSession: record.PersistSession,
            User: MapUser(user));
    }

    private async Task<string> BuildUniqueDefaultUsernameAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        string prefix = normalizedEmail.Split('@')[0];
        string sanitized = NonUsernameCharsRegex().Replace(prefix, string.Empty);
        if (sanitized.Length < GameRules.MinUsernameLength)
        {
            sanitized = "player";
        }

        if (sanitized.Length > 16)
        {
            sanitized = sanitized[..16];
        }

        string candidate = sanitized;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            UserAccount? collision = await _userRepository.GetByUsernameAsync(candidate, cancellationToken);
            if (collision is null)
            {
                return candidate;
            }

            candidate = $"{sanitized}_{_tokenService.GenerateNumericOtp(4)}";
        }

        return $"player_{Guid.NewGuid().ToString("N")[..6]}";
    }

    private static string NormalizeAndValidateEmail(string rawEmail)
    {
        string trimmed = (rawEmail ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length > 254)
        {
            throw new DomainException(DomainErrorCode.InvalidInput, "Enter a valid email address.");
        }

        try
        {
            MailAddress parsed = new(trimmed);
            if (!string.Equals(parsed.Address, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                throw new DomainException(DomainErrorCode.InvalidInput, "Enter a valid email address.");
            }
        }
        catch (FormatException)
        {
            throw new DomainException(DomainErrorCode.InvalidInput, "Enter a valid email address.");
        }

        return trimmed;
    }

    private static bool CryptographicEquals(string left, string right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        int diff = 0;
        for (int i = 0; i < left.Length; i++)
        {
            diff |= left[i] ^ right[i];
        }

        return diff == 0;
    }

    private static AuthenticatedUserDto MapUser(UserAccount user)
    {
        return new AuthenticatedUserDto(
            Id: user.Id,
            Username: user.Username,
            Email: user.IsGuest ? null : user.Email,
            IsGuest: user.IsGuest,
            RequiresUsernameSetup: user.RequiresUsernameSetup,
            UnfinishedSessionIds: user.IsGuest
                ? Array.Empty<string>()
                : user.UnfinishedSessionIds.ToArray());
    }

    [GeneratedRegex(@"^[a-zA-Z0-9_-]{3,24}$")]
    private static partial Regex UsernameRegex();

    [GeneratedRegex(@"[^a-zA-Z0-9_-]+")]
    private static partial Regex NonUsernameCharsRegex();
}
