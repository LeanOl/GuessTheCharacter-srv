using System.Security.Cryptography;
using System.Text;
using GuessTheCharacter.Api.Security;
using GuessTheCharacter.Domain.Exceptions;
using GuessTheCharacter.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Api.Middleware;

public sealed class ClientOriginAndCsrfMiddleware
{
    private static readonly HashSet<string> SafeMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Get,
        HttpMethods.Head,
        HttpMethods.Options
    };

    private static readonly HashSet<string> CsrfExemptPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/auth/request-otp",
        "/api/auth/verify-otp",
        "/api/auth/guest"
    };

    private readonly RequestDelegate _next;
    private readonly HashSet<string> _allowedOrigins;

    public ClientOriginAndCsrfMiddleware(RequestDelegate next, IOptions<AuthOptions> authOptions)
    {
        _next = next;
        _allowedOrigins = authOptions.Value.AllowedOrigins
            .Select(NormalizeOrigin)
            .Where(o => !string.IsNullOrEmpty(o))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/api") || SafeMethods.Contains(context.Request.Method))
        {
            await _next(context);
            return;
        }

        ValidateOriginHeader(context.Request);

        if (!CsrfExemptPaths.Contains(context.Request.Path.Value ?? string.Empty))
        {
            ValidateDoubleSubmitCsrf(context.Request);
        }

        await _next(context);
    }

    private void ValidateOriginHeader(HttpRequest request)
    {
        string? origin = request.Headers.Origin.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(origin))
        {
            string? referer = request.Headers.Referer.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(referer) && Uri.TryCreate(referer, UriKind.Absolute, out Uri? refererUri))
            {
                origin = $"{refererUri.Scheme}://{refererUri.Authority}";
            }
        }

        if (string.IsNullOrWhiteSpace(origin))
        {
            throw new DomainException(
                DomainErrorCode.Forbidden,
                "Requests must originate from the authorized web client.");
        }

        string normalized = NormalizeOrigin(origin);
        if (!_allowedOrigins.Contains(normalized))
        {
            throw new DomainException(
                DomainErrorCode.Forbidden,
                "Origin is not authorized to access this API.");
        }
    }

    private static void ValidateDoubleSubmitCsrf(HttpRequest request)
    {
        string? cookieToken = request.Cookies[AuthCookieNames.CsrfToken];
        string? headerToken = request.Headers[AuthCookieNames.CsrfHeader].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(cookieToken) || string.IsNullOrWhiteSpace(headerToken))
        {
            throw new DomainException(
                DomainErrorCode.Forbidden,
                "Missing anti-CSRF verification token.");
        }

        byte[] cookieBytes = Encoding.UTF8.GetBytes(cookieToken);
        byte[] headerBytes = Encoding.UTF8.GetBytes(headerToken);
        if (cookieBytes.Length != headerBytes.Length || !CryptographicOperations.FixedTimeEquals(cookieBytes, headerBytes))
        {
            throw new DomainException(
                DomainErrorCode.Forbidden,
                "Invalid anti-CSRF verification token.");
        }
    }

    private static string NormalizeOrigin(string origin)
    {
        return origin.Trim().TrimEnd('/');
    }
}
