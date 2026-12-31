using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Application.Abstractions.Persistence;

public interface ICharacterRepository
{
    Task<IReadOnlyList<CharacterIndexEntry>> GetIndexAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CharacterProfile>> GetAllAsync(CancellationToken cancellationToken);
    Task<CharacterProfile?> GetByIdAsync(string characterId, CancellationToken cancellationToken);
    Task<CharacterIndexEntry?> FindIndexByIdAsync(string characterId, CancellationToken cancellationToken);
    Task<CharacterIndexEntry?> FindIndexByGuessAsync(
        string candidateName,
        IReadOnlyCollection<string>? preferredCategories,
        CancellationToken cancellationToken);
    Task UpsertManyAsync(IEnumerable<CharacterProfile> characters, CancellationToken cancellationToken);
    Task DeleteManyByIdsAsync(IEnumerable<string> characterIds, CancellationToken cancellationToken);
}
