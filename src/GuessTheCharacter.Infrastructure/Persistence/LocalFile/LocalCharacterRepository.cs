using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Infrastructure.Options;
using GuessTheCharacter.Infrastructure.Persistence.Cosmos;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Infrastructure.Persistence.LocalFile;

internal sealed class LocalCharacterRepository : ICharacterRepository
{
    private readonly LocalJsonCollection<CharacterDocument> _store;
    private readonly object _cacheLock = new();
    private IReadOnlyList<CharacterIndexEntry>? _cachedIndex;
    private Dictionary<string, CharacterIndexEntry>? _cachedIndexById;
    private Dictionary<string, CharacterProfile>? _cachedProfilesById;

    public LocalCharacterRepository(IOptions<DatabaseOptions> options)
    {
        _store = new LocalJsonCollection<CharacterDocument>(options, "characters.json");
    }

    public async Task<IReadOnlyList<CharacterIndexEntry>> GetIndexAsync(CancellationToken cancellationToken)
    {
        if (_cachedIndex is not null)
        {
            return _cachedIndex;
        }

        await EnsureLoadedAsync(cancellationToken);
        return _cachedIndex!;
    }

    public async Task<IReadOnlyList<CharacterProfile>> GetAllAsync(CancellationToken cancellationToken)
    {
        await EnsureLoadedAsync(cancellationToken);
        return _cachedProfilesById!.Values.ToArray();
    }

    public async Task<CharacterProfile?> GetByIdAsync(string characterId, CancellationToken cancellationToken)
    {
        await EnsureLoadedAsync(cancellationToken);
        return _cachedProfilesById!.TryGetValue(characterId, out CharacterProfile? found) ? found : null;
    }

    public async Task<CharacterIndexEntry?> FindIndexByIdAsync(string characterId, CancellationToken cancellationToken)
    {
        await EnsureLoadedAsync(cancellationToken);
        return _cachedIndexById!.TryGetValue(characterId, out CharacterIndexEntry? found) ? found : null;
    }

    public async Task<CharacterIndexEntry?> FindIndexByGuessAsync(
        string candidateName,
        IReadOnlyCollection<string>? preferredCategories,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<CharacterIndexEntry> index = await GetIndexAsync(cancellationToken);
        return CharacterGuessMatcher.Resolve(index, candidateName, preferredCategories);
    }

    public async Task UpsertManyAsync(IEnumerable<CharacterProfile> characters, CancellationToken cancellationToken)
    {
        List<CharacterDocument> incoming = characters.Select(CharacterDocument.FromDomain).ToList();
        await _store.MutateAsync(items =>
        {
            Dictionary<string, int> positions = new(StringComparer.Ordinal);
            for (int i = 0; i < items.Count; i++)
            {
                positions[items[i].Id] = i;
            }

            foreach (CharacterDocument doc in incoming)
            {
                if (positions.TryGetValue(doc.Id, out int existingIndex))
                {
                    items[existingIndex] = doc;
                }
                else
                {
                    positions[doc.Id] = items.Count;
                    items.Add(doc);
                }
            }
        }, cancellationToken);

        InvalidateCache();
    }

    public async Task DeleteManyByIdsAsync(IEnumerable<string> characterIds, CancellationToken cancellationToken)
    {
        HashSet<string> removeSet = new(characterIds, StringComparer.Ordinal);
        if (removeSet.Count == 0)
        {
            return;
        }

        await _store.MutateAsync(items =>
        {
            items.RemoveAll(doc => removeSet.Contains(doc.Id));
        }, cancellationToken);

        InvalidateCache();
    }

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_cachedIndex is not null)
        {
            return;
        }

        IReadOnlyList<CharacterDocument> docs = await _store.ReadAllAsync(cancellationToken);
        lock (_cacheLock)
        {
            if (_cachedIndex is not null)
            {
                return;
            }

            Dictionary<string, CharacterProfile> profiles = new(docs.Count, StringComparer.Ordinal);
            List<CharacterIndexEntry> indexList = new(docs.Count);
            Dictionary<string, CharacterIndexEntry> indexById = new(docs.Count, StringComparer.Ordinal);

            foreach (CharacterDocument doc in docs)
            {
                CharacterProfile profile = doc.ToDomain();
                CharacterIndexEntry entry = profile.ToIndexEntry();
                profiles[profile.Id] = profile;
                indexList.Add(entry);
                indexById[entry.Id] = entry;
            }

            _cachedProfilesById = profiles;
            _cachedIndex = indexList.ToArray();
            _cachedIndexById = indexById;
        }
    }

    private void InvalidateCache()
    {
        lock (_cacheLock)
        {
            _cachedIndex = null;
            _cachedIndexById = null;
            _cachedProfilesById = null;
        }
    }
}
