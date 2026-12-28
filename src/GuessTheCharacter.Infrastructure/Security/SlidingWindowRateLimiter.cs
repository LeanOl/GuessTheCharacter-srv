using System.Collections.Concurrent;
using GuessTheCharacter.Application.Abstractions.Security;
using GuessTheCharacter.Application.Abstractions.System;

namespace GuessTheCharacter.Infrastructure.Security;

public sealed class SlidingWindowRateLimiter : IRateLimiter
{
    private readonly ConcurrentDictionary<string, BucketState> _buckets = new(StringComparer.Ordinal);
    private readonly IClock _clock;

    public SlidingWindowRateLimiter(IClock clock)
    {
        _clock = clock;
    }

    public RateLimitDecision TryAcquire(string bucketKey, int maxRequests, TimeSpan window)
    {
        DateTimeOffset now = _clock.UtcNow;
        BucketState bucket = _buckets.GetOrAdd(bucketKey, _ => new BucketState());

        lock (bucket.SyncRoot)
        {
            DateTimeOffset cutoff = now - window;
            while (bucket.Timestamps.Count > 0 && bucket.Timestamps.Peek() <= cutoff)
            {
                bucket.Timestamps.Dequeue();
            }

            if (bucket.Timestamps.Count >= maxRequests)
            {
                DateTimeOffset oldest = bucket.Timestamps.Peek();
                int retryAfter = Math.Max(1, (int)Math.Ceiling((oldest + window - now).TotalSeconds));
                return new RateLimitDecision(Allowed: false, RetryAfterSeconds: retryAfter);
            }

            bucket.Timestamps.Enqueue(now);
            return new RateLimitDecision(Allowed: true, RetryAfterSeconds: 0);
        }
    }

    private sealed class BucketState
    {
        public object SyncRoot { get; } = new();
        public Queue<DateTimeOffset> Timestamps { get; } = new();
    }
}
