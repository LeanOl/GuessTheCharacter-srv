using System.Security.Cryptography;
using GuessTheCharacter.Application.Abstractions.System;
using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Infrastructure.SystemServices;

public sealed class CryptoRandomCharacterSelector : IRandomCharacterSelector
{
    public CharacterProfile SelectRandom(IReadOnlyList<CharacterProfile> candidates)
    {
        int index = RandomNumberGenerator.GetInt32(0, candidates.Count);
        return candidates[index];
    }
}
