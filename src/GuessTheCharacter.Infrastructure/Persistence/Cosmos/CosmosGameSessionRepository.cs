using System.Net;
using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Domain.Enums;
using Microsoft.Azure.Cosmos;

namespace GuessTheCharacter.Infrastructure.Persistence.Cosmos;

internal sealed class CosmosGameSessionRepository : IGameSessionRepository
{
    private readonly CosmosDatabaseContext _context;

    public CosmosGameSessionRepository(CosmosDatabaseContext context)
    {
        _context = context;
    }

    public async Task<GameSession?> GetByIdAsync(string sessionId, string userId, CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.SessionsContainerName,
            cancellationToken);

        try
        {
            ItemResponse<GameSessionDocument> response = await container.ReadItemAsync<GameSessionDocument>(
                sessionId,
                new PartitionKey(userId),
                cancellationToken: cancellationToken);
            return response.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<GameSession>> GetActiveByUserIdAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.SessionsContainerName,
            cancellationToken);

        QueryDefinition query = new QueryDefinition("SELECT * FROM c WHERE c.userId = @userId AND c.status = @status")
            .WithParameter("@userId", userId)
            .WithParameter("@status", (int)GameStatus.Active);

        List<GameSession> results = new();
        using FeedIterator<GameSessionDocument> iterator = container.GetItemQueryIterator<GameSessionDocument>(
            query,
            requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(userId) });

        while (iterator.HasMoreResults)
        {
            FeedResponse<GameSessionDocument> page = await iterator.ReadNextAsync(cancellationToken);
            results.AddRange(page.Select(doc => doc.ToDomain()));
        }

        return results;
    }

    public async Task UpsertAsync(GameSession session, CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.SessionsContainerName,
            cancellationToken);

        GameSessionDocument document = GameSessionDocument.FromDomain(session);
        await container.UpsertItemAsync(
            document,
            new PartitionKey(document.UserId),
            cancellationToken: cancellationToken);
    }
}
