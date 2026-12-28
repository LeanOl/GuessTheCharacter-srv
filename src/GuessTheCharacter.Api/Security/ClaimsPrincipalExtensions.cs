using System.Security.Claims;
using GuessTheCharacter.Domain.Exceptions;

namespace GuessTheCharacter.Api.Security;

public static class ClaimsPrincipalExtensions
{
    public static string GetRequiredUserId(this ClaimsPrincipal principal)
    {
        string? userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub");

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new DomainException(DomainErrorCode.Unauthorized, "Authenticated user identifier is missing.");
        }

        return userId;
    }
}
