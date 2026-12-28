using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Domain.Entities;
using Microsoft.Azure.Cosmos;

namespace GuessTheCharacter.Infrastructure.Persistence.Cosmos;

internal sealed class CosmosCharacterRepository : ICharacterRepository
{
    private readonly CosmosDatabaseContext _context;
    private readonly SemaphoreSlim _cacheLock = new(1, 1);
    private IReadOnlyList<CharacterProfile>? _cachedAll;
    private Dictionary<string, CharacterProfile>? _cachedById;

    public CosmosCharacterRepository(CosmosDatabaseContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<CharacterProfile>> GetAllAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<CharacterProfile>? snapshot = _cachedAll;
        if (snapshot is not null)
        {
            return snapshot;
        }

        await _cacheLock.WaitAsync(cancellationToken);
        try
        {
            if (_cachedAll is not null)
            {
                return _cachedAll;
            }

            Container container = await _context.GetContainerAsync(
                CosmosDatabaseContext.CharactersContainerName,
                cancellationToken);

            List<CharacterProfile> results = new();
            using FeedIterator<CharacterDocument> iterator = container.GetItemQueryIterator<CharacterDocument>(
                new QueryDefinition("SELECT * FROM c"));

            while (iterator.HasMoreResults)
            {
                FeedResponse<CharacterDocument> page = await iterator.ReadNextAsync(cancellationToken);
                results.AddRange(page.Select(doc => doc.ToDomain()));
            }

            _cachedAll = results.ToArray();
            _cachedById = results.ToDictionary(c => c.Id, StringComparer.Ordinal);
            return _cachedAll;
        }
        finally
        {
            _cacheLock.Release();
        }
    }

    public async Task<CharacterProfile?> GetByIdAsync(string characterId, CancellationToken cancellationToken)
    {
        if (_cachedById is null)
        {
            await GetAllAsync(cancellationToken);
        }

        return _cachedById is not null && _cachedById.TryGetValue(characterId, out CharacterProfile? found)
            ? found
            : null;
    }

    public async Task<CharacterProfile?> FindByNameOrAliasAsync(
        string candidateName,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<CharacterProfile> all = await GetAllAsync(cancellationToken);
        return all.FirstOrDefault(character => character.MatchesGuess(candidateName));
    }

    public async Task UpsertManyAsync(IEnumerable<CharacterProfile> characters, CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.CharactersContainerName,
            cancellationToken);

        CharacterDocument[] documents = characters.Select(CharacterDocument.FromDomain).ToArray();
        const int batchSize = 5;

        for (int i = 0; i < documents.Length; i += batchSize)
        {
            IEnumerable<Task> batchTasks = documents
                .Skip(i)
                .Take(batchSize)
                .Select(doc => container.UpsertItemAsync(
                    doc,
                    new PartitionKey(doc.Id),
                    cancellationToken: cancellationToken));

            await Task.WhenAll(batchTasks);
            if (i + batchSize < documents.Length)
            {
                await Task.Delay(60, cancellationToken);
            }
        }

        await _cacheLock.WaitAsync(cancellationToken);
        try
        {
            _cachedAll = null;
            _cachedById = null;
        }
        finally
        {
            _cacheLock.Release();
        }
    }
}
