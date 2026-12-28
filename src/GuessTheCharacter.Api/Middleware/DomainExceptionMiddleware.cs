using System.Text.Json;
using GuessTheCharacter.Domain.Exceptions;

namespace GuessTheCharacter.Api.Middleware;

public sealed class DomainExceptionMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly RequestDelegate _next;
    private readonly ILogger<DomainExceptionMiddleware> _logger;

    public DomainExceptionMiddleware(RequestDelegate next, ILogger<DomainExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (DomainException ex)
        {
            await WriteErrorAsync(context, MapStatusCode(ex.Code), ex.Code.ToString(), ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled server error while processing {Path}", context.Request.Path);
            await WriteErrorAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "InternalServerError",
                "An unexpected error occurred.");
        }
    }

    private static int MapStatusCode(DomainErrorCode code) => code switch
    {
        DomainErrorCode.InvalidInput => StatusCodes.Status400BadRequest,
        DomainErrorCode.InvalidCharacterGuess => StatusCodes.Status400BadRequest,
        DomainErrorCode.InvalidGamePhase => StatusCodes.Status409Conflict,
        DomainErrorCode.SessionAlreadyEnded => StatusCodes.Status409Conflict,
        DomainErrorCode.UsernameTaken => StatusCodes.Status409Conflict,
        DomainErrorCode.SessionNotFound => StatusCodes.Status404NotFound,
        DomainErrorCode.CharacterNotFound => StatusCodes.Status404NotFound,
        DomainErrorCode.Unauthorized => StatusCodes.Status401Unauthorized,
        DomainErrorCode.OtpInvalid => StatusCodes.Status401Unauthorized,
        DomainErrorCode.OtpExpired => StatusCodes.Status401Unauthorized,
        DomainErrorCode.OtpLockedOut => StatusCodes.Status429TooManyRequests,
        DomainErrorCode.Forbidden => StatusCodes.Status403Forbidden,
        DomainErrorCode.RateLimitExceeded => StatusCodes.Status429TooManyRequests,
        DomainErrorCode.ExternalServiceUnavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest
    };

    private static Task WriteErrorAsync(HttpContext context, int statusCode, string code, string message)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        string body = JsonSerializer.Serialize(new { code, message }, JsonOptions);
        return context.Response.WriteAsync(body);
    }
}
