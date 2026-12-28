using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Application.Abstractions.Security;

public interface ITokenService
{
    string GenerateAccessToken(UserAccount user, DateTimeOffset issuedAtUtc);
    string GenerateOpaqueToken();
    string GenerateNumericOtp(int length);
    string ComputeSha256Hash(string rawValue);
}
