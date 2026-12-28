using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GuessTheCharacter.Application.Abstractions.Security;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Domain.Policies;
using GuessTheCharacter.Infrastructure.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace GuessTheCharacter.Infrastructure.Security;

public sealed class JwtTokenService : ITokenService
{
    private readonly AuthOptions _authOptions;
    private readonly SymmetricSecurityKey _signingKey;

    public JwtTokenService(IOptions<AuthOptions> authOptions)
    {
        _authOptions = authOptions.Value;
        byte[] keyBytes = Encoding.UTF8.GetBytes(_authOptions.JwtSigningKey);
        if (keyBytes.Length < 32)
        {
            throw new InvalidOperationException("Auth:JwtSigningKey must be at least 32 bytes long.");
        }

        _signingKey = new SymmetricSecurityKey(keyBytes);
    }

    public string GenerateAccessToken(UserAccount user, DateTimeOffset issuedAtUtc)
    {
        Claim[] claims =
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.NameIdentifier, user.Id),
            new("username", user.Username),
            new("is_guest", user.IsGuest ? "true" : "false"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        SigningCredentials credentials = new(_signingKey, SecurityAlgorithms.HmacSha256);
        JwtSecurityToken token = new(
            issuer: _authOptions.JwtIssuer,
            audience: _authOptions.JwtAudience,
            claims: claims,
            notBefore: issuedAtUtc.UtcDateTime,
            expires: issuedAtUtc.AddMinutes(GameRules.AccessTokenLifetimeMinutes).UtcDateTime,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateOpaqueToken()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public string GenerateNumericOtp(int length)
    {
        char[] digits = new char[length];
        for (int i = 0; i < length; i++)
        {
            digits[i] = (char)('0' + RandomNumberGenerator.GetInt32(0, 10));
        }

        return new string(digits);
    }

    public string ComputeSha256Hash(string rawValue)
    {
        byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawValue));
        return Convert.ToHexString(hashBytes);
    }
}
