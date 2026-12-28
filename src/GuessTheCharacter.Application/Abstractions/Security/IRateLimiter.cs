namespace GuessTheCharacter.Application.Abstractions.Security;

public sealed record RateLimitDecision(bool Allowed, int RetryAfterSeconds);

public interface IRateLimiter
{
    RateLimitDecision TryAcquire(string bucketKey, int maxRequests, TimeSpan window);
}
