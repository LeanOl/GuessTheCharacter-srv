using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Application.Abstractions.Persistence;

public interface ICharacterRepository
{
    Task<IReadOnlyList<CharacterProfile>> GetAllAsync(CancellationToken cancellationToken);
    Task<CharacterProfile?> GetByIdAsync(string characterId, CancellationToken cancellationToken);
    Task<CharacterProfile?> FindByNameOrAliasAsync(string candidateName, CancellationToken cancellationToken);
    Task UpsertManyAsync(IEnumerable<CharacterProfile> characters, CancellationToken cancellationToken);
}
