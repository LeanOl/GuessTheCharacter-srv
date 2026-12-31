using System.Collections.Concurrent;
using System.Net;
using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Domain.Entities;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging;

namespace GuessTheCharacter.Infrastructure.Persistence.Cosmos;

internal sealed class CosmosCharacterRepository : ICharacterRepository
{
    private const int MaxCachedFullProfiles = 256;

    private readonly CosmosDatabaseContext _context;
    private readonly ILogger<CosmosCharacterRepository> _logger;
    private readonly SemaphoreSlim _indexLock = new(1, 1);
    private readonly ConcurrentDictionary<string, CharacterProfile> _profileCache = new(StringComparer.Ordinal);
    private IReadOnlyList<CharacterIndexEntry>? _cachedIndex;
    private Dictionary<string, CharacterIndexEntry>? _cachedIndexById;

    public CosmosCharacterRepository(
        CosmosDatabaseContext context,
        ILogger<CosmosCharacterRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<IReadOnlyList<CharacterIndexEntry>> GetIndexAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<CharacterIndexEntry>? snapshot = _cachedIndex;
        if (snapshot is not null)
        {
            return snapshot;
        }

        await _indexLock.WaitAsync(cancellationToken);
        try
        {
            if (_cachedIndex is not null)
            {
                return _cachedIndex;
            }

            Container container = await _context.GetContainerAsync(
                CosmosDatabaseContext.CharactersContainerName,
                cancellationToken);

            List<CharacterIndexEntry> results = new();
            QueryDefinition projectionQuery = new(
                "SELECT c.id, c.name, c.aliases, c.franchise, c.medium FROM c");

            using FeedIterator<CharacterIndexDocument> iterator = container.GetItemQueryIterator<CharacterIndexDocument>(
                projectionQuery,
                requestOptions: new QueryRequestOptions { MaxItemCount = 1000 });

            while (iterator.HasMoreResults)
            {
                FeedResponse<CharacterIndexDocument> page = await iterator.ReadNextAsync(cancellationToken);
                results.AddRange(page.Select(doc => doc.ToDomain()));
            }

            _cachedIndex = results.ToArray();
            _cachedIndexById = results.ToDictionary(c => c.Id, StringComparer.Ordinal);
            return _cachedIndex;
        }
        finally
        {
            _indexLock.Release();
        }
    }

    public async Task<IReadOnlyList<CharacterProfile>> GetAllAsync(CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.CharactersContainerName,
            cancellationToken);

        List<CharacterProfile> results = new();
        using FeedIterator<CharacterDocument> iterator = container.GetItemQueryIterator<CharacterDocument>(
            new QueryDefinition("SELECT * FROM c"),
            requestOptions: new QueryRequestOptions { MaxItemCount = 500 });

        while (iterator.HasMoreResults)
        {
            FeedResponse<CharacterDocument> page = await iterator.ReadNextAsync(cancellationToken);
            results.AddRange(page.Select(doc => doc.ToDomain()));
        }

        return results.ToArray();
    }

    public async Task<CharacterProfile?> GetByIdAsync(string characterId, CancellationToken cancellationToken)
    {
        if (_profileCache.TryGetValue(characterId, out CharacterProfile? cached))
        {
            return cached;
        }

        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.CharactersContainerName,
            cancellationToken);

        try
        {
            ItemResponse<CharacterDocument> response = await container.ReadItemAsync<CharacterDocument>(
                characterId,
                new PartitionKey(characterId),
                cancellationToken: cancellationToken);

            CharacterProfile profile = response.Resource.ToDomain();
            if (_profileCache.Count >= MaxCachedFullProfiles)
            {
                _profileCache.Clear();
            }

            _profileCache[characterId] = profile;
            return profile;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<CharacterIndexEntry?> FindIndexByIdAsync(string characterId, CancellationToken cancellationToken)
    {
        if (_cachedIndexById is null)
        {
            await GetIndexAsync(cancellationToken);
        }

        return _cachedIndexById is not null && _cachedIndexById.TryGetValue(characterId, out CharacterIndexEntry? found)
            ? found
            : null;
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
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.CharactersContainerName,
            cancellationToken);

        CharacterDocument[] documents = characters.Select(CharacterDocument.FromDomain).ToArray();
        const int batchSize = 15;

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
            int processed = Math.Min(i + batchSize, documents.Length);
            if (processed % 500 < batchSize || processed == documents.Length)
            {
                _logger.LogInformation("Cosmos upsert progress: {Processed}/{Total}", processed, documents.Length);
            }
        }

        await InvalidateCachesAsync(cancellationToken);
    }

    public async Task DeleteManyByIdsAsync(IEnumerable<string> characterIds, CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.CharactersContainerName,
            cancellationToken);

        string[] ids = characterIds.ToArray();
        const int batchSize = 15;

        for (int i = 0; i < ids.Length; i += batchSize)
        {
            IEnumerable<Task> batchTasks = ids
                .Skip(i)
                .Take(batchSize)
                .Select(id => DeleteIgnoringNotFoundAsync(container, id, cancellationToken));

            await Task.WhenAll(batchTasks);
        }

        await InvalidateCachesAsync(cancellationToken);
    }

    private static async Task DeleteIgnoringNotFoundAsync(
        Container container,
        string characterId,
        CancellationToken cancellationToken)
    {
        try
        {
            await container.DeleteItemAsync<CharacterDocument>(
                characterId,
                new PartitionKey(characterId),
                cancellationToken: cancellationToken);
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
        }
    }

    private async Task InvalidateCachesAsync(CancellationToken cancellationToken)
    {
        await _indexLock.WaitAsync(cancellationToken);
        try
        {
            _cachedIndex = null;
            _cachedIndexById = null;
            _profileCache.Clear();
        }
        finally
        {
            _indexLock.Release();
        }
    }
}
