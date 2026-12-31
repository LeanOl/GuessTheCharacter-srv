using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Application.Abstractions.System;

public interface IRandomCharacterSelector
{
    CharacterIndexEntry SelectRandom(IReadOnlyList<CharacterIndexEntry> candidates);
}
