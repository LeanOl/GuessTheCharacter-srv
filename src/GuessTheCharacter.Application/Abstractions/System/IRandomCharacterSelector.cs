using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Application.Abstractions.System;

public interface IRandomCharacterSelector
{
    CharacterProfile SelectRandom(IReadOnlyList<CharacterProfile> candidates);
}
