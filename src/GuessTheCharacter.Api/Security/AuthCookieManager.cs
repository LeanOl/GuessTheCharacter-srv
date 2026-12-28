using System.Security.Cryptography;
using GuessTheCharacter.Application.Contracts;
using GuessTheCharacter.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Api.Security;

public sealed class AuthCookieManager
{
    private readonly AuthOptions _options;

    public AuthCookieManager(IOptions<AuthOptions> options)
    {
        _options = options.Value;
    }

    public string SetSessionCookies(HttpResponse response, IssuedSessionTokens tokens)
    {
        SameSiteMode sameSite = ParseSameSite(_options.CookieSameSite);
        bool secure = _options.RequireHttpsCookies || sameSite == SameSiteMode.None;

        response.Cookies.Append(AuthCookieNames.AccessToken, tokens.AccessToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite,
            Path = "/",
            Expires = tokens.AccessTokenExpiresAtUtc
        });

        CookieOptions refreshOptions = new()
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite,
            Path = "/api/auth"
        };

        if (tokens.PersistSession)
        {
            refreshOptions.Expires = tokens.RefreshTokenExpiresAtUtc;
        }

        response.Cookies.Append(AuthCookieNames.RefreshToken, tokens.RefreshToken, refreshOptions);

        return EnsureCsrfCookie(response, existingToken: null, tokens.PersistSession ? tokens.RefreshTokenExpiresAtUtc : null);
    }

    public string EnsureCsrfCookie(HttpResponse response, string? existingToken, DateTimeOffset? expires = null)
    {
        if (!string.IsNullOrWhiteSpace(existingToken))
        {
            return existingToken;
        }

        SameSiteMode sameSite = ParseSameSite(_options.CookieSameSite);
        bool secure = _options.RequireHttpsCookies || sameSite == SameSiteMode.None;

        string csrfToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        CookieOptions csrfOptions = new()
        {
            HttpOnly = false,
            Secure = secure,
            SameSite = sameSite,
            Path = "/"
        };

        if (expires.HasValue)
        {
            csrfOptions.Expires = expires.Value;
        }

        response.Cookies.Append(AuthCookieNames.CsrfToken, csrfToken, csrfOptions);
        return csrfToken;
    }

    public void ClearSessionCookies(HttpResponse response)
    {
        SameSiteMode sameSite = ParseSameSite(_options.CookieSameSite);
        bool secure = _options.RequireHttpsCookies || sameSite == SameSiteMode.None;

        CookieOptions rootDelete = new()
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite,
            Path = "/"
        };

        CookieOptions authDelete = new()
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite,
            Path = "/api/auth"
        };

        CookieOptions csrfDelete = new()
        {
            HttpOnly = false,
            Secure = secure,
            SameSite = sameSite,
            Path = "/"
        };

        response.Cookies.Delete(AuthCookieNames.AccessToken, rootDelete);
        response.Cookies.Delete(AuthCookieNames.RefreshToken, authDelete);
        response.Cookies.Delete(AuthCookieNames.CsrfToken, csrfDelete);
    }

    private static SameSiteMode ParseSameSite(string value)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            "strict" => SameSiteMode.Strict,
            "none" => SameSiteMode.None,
            _ => SameSiteMode.Lax
        };
    }
}
