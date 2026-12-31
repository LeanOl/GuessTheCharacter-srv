namespace GuessTheCharacter.Infrastructure.Options;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public string Provider { get; set; } = "LocalFile";
    public string LocalDataDirectory { get; set; } = "local-data";
    public string CosmosConnectionString { get; set; } = string.Empty;
    public string CosmosDatabaseName { get; set; } = "GuessTheCharacter";
    public int CosmosSharedThroughputRu { get; set; } = 400;
    public string SeedFilePath { get; set; } = "data/characters.seed.json";
    public bool SeedOnStartup { get; set; } = true;
}
