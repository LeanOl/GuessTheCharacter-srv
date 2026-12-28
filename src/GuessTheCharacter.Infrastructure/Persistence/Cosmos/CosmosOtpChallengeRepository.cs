using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Domain.Entities;
using Microsoft.Azure.Cosmos;

namespace GuessTheCharacter.Infrastructure.Persistence.Cosmos;

internal sealed class CosmosOtpChallengeRepository : IOtpChallengeRepository
{
    private readonly CosmosDatabaseContext _context;

    public CosmosOtpChallengeRepository(CosmosDatabaseContext context)
    {
        _context = context;
    }

    public async Task<OtpChallenge?> GetLatestByEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.AuthTokensContainerName,
            cancellationToken);

        string partitionKey = $"otp:{normalizedEmail}";
        QueryDefinition query = new QueryDefinition(
            "SELECT * FROM c WHERE c.partitionKey = @pk AND c.documentType = 'otp'")
            .WithParameter("@pk", partitionKey);

        List<OtpChallengeDocument> matches = new();
        using FeedIterator<OtpChallengeDocument> iterator = container.GetItemQueryIterator<OtpChallengeDocument>(
            query,
            requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(partitionKey) });

        while (iterator.HasMoreResults)
        {
            FeedResponse<OtpChallengeDocument> page = await iterator.ReadNextAsync(cancellationToken);
            matches.AddRange(page);
        }

        return matches
            .OrderByDescending(c => c.CreatedAtUtc)
            .FirstOrDefault()?
            .ToDomain();
    }

    public async Task UpsertAsync(OtpChallenge challenge, CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.AuthTokensContainerName,
            cancellationToken);

        OtpChallengeDocument document = OtpChallengeDocument.FromDomain(challenge);
        await container.UpsertItemAsync(
            document,
            new PartitionKey(document.PartitionKey),
            cancellationToken: cancellationToken);
    }
}
