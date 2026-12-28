using GuessTheCharacter.Infrastructure.Options;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Infrastructure.Persistence.Cosmos;

internal sealed class CosmosDatabaseContext
{
    public const string CharactersContainerName = "characters";
    public const string UsersContainerName = "users";
    public const string SessionsContainerName = "sessions";
    public const string AuthTokensContainerName = "authTokens";

    private readonly CosmosClient _client;
    private readonly DatabaseOptions _options;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _initialized;

    public CosmosDatabaseContext(CosmosClient client, IOptions<DatabaseOptions> options)
    {
        _client = client;
        _options = options.Value;
    }

    public async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        if (_initialized)
        {
            return;
        }

        await _initLock.WaitAsync(cancellationToken);
        try
        {
            if (_initialized)
            {
                return;
            }

            ThroughputProperties sharedThroughput = ThroughputProperties.CreateManualThroughput(
                Math.Clamp(_options.CosmosSharedThroughputRu, 400, 1000));

            DatabaseResponse databaseResponse = await _client.CreateDatabaseIfNotExistsAsync(
                _options.CosmosDatabaseName,
                sharedThroughput,
                cancellationToken: cancellationToken);

            Database database = databaseResponse.Database;

            await database.CreateContainerIfNotExistsAsync(
                new ContainerProperties(CharactersContainerName, "/id"),
                cancellationToken: cancellationToken);

            await database.CreateContainerIfNotExistsAsync(
                new ContainerProperties(UsersContainerName, "/id"),
                cancellationToken: cancellationToken);

            await database.CreateContainerIfNotExistsAsync(
                new ContainerProperties(SessionsContainerName, "/userId") { DefaultTimeToLive = -1 },
                cancellationToken: cancellationToken);

            await database.CreateContainerIfNotExistsAsync(
                new ContainerProperties(AuthTokensContainerName, "/partitionKey") { DefaultTimeToLive = -1 },
                cancellationToken: cancellationToken);

            _initialized = true;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async Task<Container> GetContainerAsync(string containerName, CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        return _client.GetContainer(_options.CosmosDatabaseName, containerName);
    }
}
