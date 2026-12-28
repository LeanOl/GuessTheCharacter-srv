using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Infrastructure.Options;
using GuessTheCharacter.Infrastructure.Persistence.Cosmos;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Infrastructure.Persistence.LocalFile;

internal sealed class LocalCharacterRepository : ICharacterRepository
{
    private readonly LocalJsonCollection<CharacterDocument> _store;

    public LocalCharacterRepository(IOptions<DatabaseOptions> options)
    {
        _store = new LocalJsonCollection<CharacterDocument>(options, "characters.json");
    }

    public async Task<IReadOnlyList<CharacterProfile>> GetAllAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<CharacterDocument> docs = await _store.ReadAllAsync(cancellationToken);
        return docs.Select(d => d.ToDomain()).ToArray();
    }

    public async Task<CharacterProfile?> GetByIdAsync(string characterId, CancellationToken cancellationToken)
    {
        IReadOnlyList<CharacterDocument> docs = await _store.ReadAllAsync(cancellationToken);
        return docs.FirstOrDefault(d => string.Equals(d.Id, characterId, StringComparison.Ordinal))?.ToDomain();
    }

    public async Task<CharacterProfile?> FindByNameOrAliasAsync(
        string candidateName,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<CharacterProfile> all = await GetAllAsync(cancellationToken);
        return all.FirstOrDefault(c => c.MatchesGuess(candidateName));
    }

    public async Task UpsertManyAsync(IEnumerable<CharacterProfile> characters, CancellationToken cancellationToken)
    {
        List<CharacterDocument> incoming = characters.Select(CharacterDocument.FromDomain).ToList();
        await _store.MutateAsync(items =>
        {
            foreach (CharacterDocument doc in incoming)
            {
                int index = items.FindIndex(x => string.Equals(x.Id, doc.Id, StringComparison.Ordinal));
                if (index >= 0)
                {
                    items[index] = doc;
                }
                else
                {
                    items.Add(doc);
                }
            }
        }, cancellationToken);
    }
}
