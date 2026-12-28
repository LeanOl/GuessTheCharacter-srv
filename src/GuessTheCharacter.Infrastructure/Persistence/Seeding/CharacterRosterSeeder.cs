using System.Text.Json;
using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Application.Abstractions.System;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Domain.Policies;
using GuessTheCharacter.Infrastructure.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Infrastructure.Persistence.Seeding;

public sealed class CharacterRosterSeeder : IHostedService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ICharacterRepository _characterRepository;
    private readonly IUserRepository _userRepository;
    private readonly IClock _clock;
    private readonly DatabaseOptions _databaseOptions;
    private readonly ILogger<CharacterRosterSeeder> _logger;

    public CharacterRosterSeeder(
        ICharacterRepository characterRepository,
        IUserRepository userRepository,
        IClock clock,
        IOptions<DatabaseOptions> databaseOptions,
        ILogger<CharacterRosterSeeder> logger)
    {
        _characterRepository = characterRepository;
        _userRepository = userRepository;
        _clock = clock;
        _databaseOptions = databaseOptions.Value;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await SeedSharedGuestAccountAsync(cancellationToken);
        await SeedCharactersAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task SeedSharedGuestAccountAsync(CancellationToken cancellationToken)
    {
        UserAccount? existingGuest = await _userRepository.GetByIdAsync(GameRules.GuestAccountId, cancellationToken);
        if (existingGuest is null)
        {
            UserAccount guest = UserAccount.CreateSharedGuest(_clock.UtcNow);
            await _userRepository.UpsertAsync(guest, cancellationToken);
            _logger.LogInformation("Initialized shared guest account {GuestId}", guest.Id);
        }
    }

    private async Task SeedCharactersAsync(CancellationToken cancellationToken)
    {
        string resolvedPath = ResolveSeedFilePath(_databaseOptions.SeedFilePath);
        if (!File.Exists(resolvedPath))
        {
            _logger.LogWarning("Character seed file not found at {SeedPath}", resolvedPath);
            return;
        }

        string rawJson = await File.ReadAllTextAsync(resolvedPath, cancellationToken);
        List<SeedCharacterRecord>? records = JsonSerializer.Deserialize<List<SeedCharacterRecord>>(rawJson, JsonOptions);
        if (records is null || records.Count == 0)
        {
            return;
        }

        IReadOnlyList<CharacterProfile> existingCharacters = await _characterRepository.GetAllAsync(cancellationToken);
        Dictionary<string, CharacterProfile> existingById = existingCharacters.ToDictionary(
            c => c.Id,
            StringComparer.Ordinal);

        List<CharacterProfile> pendingUpserts = new();
        foreach (SeedCharacterRecord record in records)
        {
            if (record.WikiSummary.Length > GameRules.MaxWikiSummaryCharacters)
            {
                throw new InvalidOperationException(
                    $"Character '{record.Id}' exceeds max profile length of {GameRules.MaxWikiSummaryCharacters} characters.");
            }

            CharacterProfile desired = new()
            {
                Id = record.Id,
                Name = record.Name,
                Aliases = record.Aliases ?? Array.Empty<string>(),
                Franchise = record.Franchise,
                Medium = record.Medium,
                WikiSummary = record.WikiSummary
            };

            if (!existingById.TryGetValue(desired.Id, out CharacterProfile? current) || !AreProfilesEqual(current, desired))
            {
                pendingUpserts.Add(desired);
            }
        }

        if (pendingUpserts.Count == 0)
        {
            _logger.LogInformation(
                "Character roster already up to date with {CharacterCount} profiles",
                existingCharacters.Count);
            return;
        }

        await _characterRepository.UpsertManyAsync(pendingUpserts, cancellationToken);
        _logger.LogInformation(
            "Upserted {UpsertedCount} new or updated character profiles (total seed size: {TotalCount})",
            pendingUpserts.Count,
            records.Count);
    }

    private static bool AreProfilesEqual(CharacterProfile left, CharacterProfile right)
    {
        return string.Equals(left.Name, right.Name, StringComparison.Ordinal)
            && string.Equals(left.Franchise, right.Franchise, StringComparison.Ordinal)
            && string.Equals(left.Medium, right.Medium, StringComparison.Ordinal)
            && string.Equals(left.WikiSummary, right.WikiSummary, StringComparison.Ordinal)
            && left.Aliases.SequenceEqual(right.Aliases, StringComparer.Ordinal);
    }

    private static string ResolveSeedFilePath(string configuredPath)
    {
        if (Path.IsPathRooted(configuredPath))
        {
            return configuredPath;
        }

        string relativeToBaseDir = Path.Combine(AppContext.BaseDirectory, configuredPath);
        if (File.Exists(relativeToBaseDir))
        {
            return relativeToBaseDir;
        }

        return Path.GetFullPath(configuredPath);
    }

    private sealed record SeedCharacterRecord(
        string Id,
        string Name,
        string[]? Aliases,
        string Franchise,
        string Medium,
        string WikiSummary);
}
