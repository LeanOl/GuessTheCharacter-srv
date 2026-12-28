namespace GuessTheCharacter.Infrastructure.Options;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string JwtSigningKey { get; set; } = string.Empty;
    public string JwtIssuer { get; set; } = "GuessTheCharacter.Api";
    public string JwtAudience { get; set; } = "GuessTheCharacter.Web";
    public bool RequireHttpsCookies { get; set; } = false;
    public string CookieSameSite { get; set; } = "Lax";
    public string[] AllowedOrigins { get; set; } = { "http://localhost:5173" };
}
