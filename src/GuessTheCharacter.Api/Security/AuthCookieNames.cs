namespace GuessTheCharacter.Api.Security;

public static class AuthCookieNames
{
    public const string AccessToken = "gtc_access";
    public const string RefreshToken = "gtc_refresh";
    public const string CsrfToken = "gtc_csrf";
    public const string CsrfHeader = "X-CSRF-Token";
}
