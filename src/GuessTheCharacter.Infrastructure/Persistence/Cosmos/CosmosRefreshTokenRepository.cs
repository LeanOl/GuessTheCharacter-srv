using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Domain.Entities;
using Microsoft.Azure.Cosmos;

namespace GuessTheCharacter.Infrastructure.Persistence.Cosmos;

internal sealed class CosmosRefreshTokenRepository : IRefreshTokenRepository
{
    private readonly CosmosDatabaseContext _context;

    public CosmosRefreshTokenRepository(CosmosDatabaseContext context)
    {
        _context = context;
    }

    public async Task<RefreshTokenRecord?> GetByTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.AuthTokensContainerName,
            cancellationToken);

        QueryDefinition query = new QueryDefinition(
            "SELECT TOP 1 * FROM c WHERE c.documentType = 'refresh' AND c.tokenHash = @tokenHash")
            .WithParameter("@tokenHash", tokenHash);

        using FeedIterator<RefreshTokenDocument> iterator = container.GetItemQueryIterator<RefreshTokenDocument>(query);
        while (iterator.HasMoreResults)
        {
            FeedResponse<RefreshTokenDocument> page = await iterator.ReadNextAsync(cancellationToken);
            RefreshTokenDocument? match = page.FirstOrDefault();
            if (match is not null)
            {
                return match.ToDomain();
            }
        }

        return null;
    }

    public async Task UpsertAsync(RefreshTokenRecord record, CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.AuthTokensContainerName,
            cancellationToken);

        RefreshTokenDocument document = RefreshTokenDocument.FromDomain(record);
        await container.UpsertItemAsync(
            document,
            new PartitionKey(document.PartitionKey),
            cancellationToken: cancellationToken);
    }

    public async Task RevokeFamilyAsync(
        string familyId,
        DateTimeOffset revokedAtUtc,
        CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.AuthTokensContainerName,
            cancellationToken);

        string partitionKey = $"refresh:{familyId}";
        QueryDefinition query = new QueryDefinition(
            "SELECT * FROM c WHERE c.partitionKey = @pk AND c.documentType = 'refresh'")
            .WithParameter("@pk", partitionKey);

        using FeedIterator<RefreshTokenDocument> iterator = container.GetItemQueryIterator<RefreshTokenDocument>(
            query,
            requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(partitionKey) });

        while (iterator.HasMoreResults)
        {
            FeedResponse<RefreshTokenDocument> page = await iterator.ReadNextAsync(cancellationToken);
            foreach (RefreshTokenDocument doc in page)
            {
                if (!doc.RevokedAtUtc.HasValue)
                {
                    doc.RevokedAtUtc = revokedAtUtc;
                    await container.UpsertItemAsync(
                        doc,
                        new PartitionKey(doc.PartitionKey),
                        cancellationToken: cancellationToken);
                }
            }
        }
    }
}
