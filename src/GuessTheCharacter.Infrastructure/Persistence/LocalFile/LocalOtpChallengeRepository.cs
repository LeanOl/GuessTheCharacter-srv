using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Infrastructure.Options;
using GuessTheCharacter.Infrastructure.Persistence.Cosmos;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Infrastructure.Persistence.LocalFile;

internal sealed class LocalOtpChallengeRepository : IOtpChallengeRepository
{
    private readonly LocalJsonCollection<OtpChallengeDocument> _store;

    public LocalOtpChallengeRepository(IOptions<DatabaseOptions> options)
    {
        _store = new LocalJsonCollection<OtpChallengeDocument>(options, "otp-challenges.json");
    }

    public async Task<OtpChallenge?> GetLatestByEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<OtpChallengeDocument> docs = await _store.ReadAllAsync(cancellationToken);
        return docs
            .Where(c => string.Equals(c.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c => c.CreatedAtUtc)
            .FirstOrDefault()?
            .ToDomain();
    }

    public async Task UpsertAsync(OtpChallenge challenge, CancellationToken cancellationToken)
    {
        OtpChallengeDocument document = OtpChallengeDocument.FromDomain(challenge);
        await _store.MutateAsync(items =>
        {
            int index = items.FindIndex(x => string.Equals(x.Id, document.Id, StringComparison.Ordinal));
            if (index >= 0)
            {
                items[index] = document;
            }
            else
            {
                items.Add(document);
            }
        }, cancellationToken);
    }
}
