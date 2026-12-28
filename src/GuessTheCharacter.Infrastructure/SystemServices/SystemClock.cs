using GuessTheCharacter.Application.Abstractions.System;

namespace GuessTheCharacter.Infrastructure.SystemServices;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
