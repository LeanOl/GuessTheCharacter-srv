namespace GuessTheCharacter.Application.Abstractions.System;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
