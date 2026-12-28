using System.Net;
using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Domain.Entities;
using Microsoft.Azure.Cosmos;

namespace GuessTheCharacter.Infrastructure.Persistence.Cosmos;

internal sealed class CosmosUserRepository : IUserRepository
{
    private readonly CosmosDatabaseContext _context;

    public CosmosUserRepository(CosmosDatabaseContext context)
    {
        _context = context;
    }

    public async Task<UserAccount?> GetByIdAsync(string userId, CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.UsersContainerName,
            cancellationToken);

        try
        {
            ItemResponse<UserDocument> response = await container.ReadItemAsync<UserDocument>(
                userId,
                new PartitionKey(userId),
                cancellationToken: cancellationToken);
            return response.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<UserAccount?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.UsersContainerName,
            cancellationToken);

        QueryDefinition query = new QueryDefinition("SELECT TOP 1 * FROM c WHERE c.email = @email")
            .WithParameter("@email", normalizedEmail);

        using FeedIterator<UserDocument> iterator = container.GetItemQueryIterator<UserDocument>(query);
        while (iterator.HasMoreResults)
        {
            FeedResponse<UserDocument> page = await iterator.ReadNextAsync(cancellationToken);
            UserDocument? match = page.FirstOrDefault();
            if (match is not null)
            {
                return match.ToDomain();
            }
        }

        return null;
    }

    public async Task<UserAccount?> GetByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.UsersContainerName,
            cancellationToken);

        QueryDefinition query = new QueryDefinition("SELECT TOP 1 * FROM c WHERE c.usernameLower = @username")
            .WithParameter("@username", username.Trim().ToLowerInvariant());

        using FeedIterator<UserDocument> iterator = container.GetItemQueryIterator<UserDocument>(query);
        while (iterator.HasMoreResults)
        {
            FeedResponse<UserDocument> page = await iterator.ReadNextAsync(cancellationToken);
            UserDocument? match = page.FirstOrDefault();
            if (match is not null)
            {
                return match.ToDomain();
            }
        }

        return null;
    }

    public async Task UpsertAsync(UserAccount user, CancellationToken cancellationToken)
    {
        Container container = await _context.GetContainerAsync(
            CosmosDatabaseContext.UsersContainerName,
            cancellationToken);

        UserDocument document = UserDocument.FromDomain(user);
        await container.UpsertItemAsync(
            document,
            new PartitionKey(document.Id),
            cancellationToken: cancellationToken);
    }
}
