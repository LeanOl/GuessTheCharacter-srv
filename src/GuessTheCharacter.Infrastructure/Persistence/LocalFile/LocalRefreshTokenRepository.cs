using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Infrastructure.Options;
using GuessTheCharacter.Infrastructure.Persistence.Cosmos;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Infrastructure.Persistence.LocalFile;

internal sealed class LocalRefreshTokenRepository : IRefreshTokenRepository
{
    private readonly LocalJsonCollection<RefreshTokenDocument> _store;

    public LocalRefreshTokenRepository(IOptions<DatabaseOptions> options)
    {
        _store = new LocalJsonCollection<RefreshTokenDocument>(options, "refresh-tokens.json");
    }

    public async Task<RefreshTokenRecord?> GetByTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<RefreshTokenDocument> docs = await _store.ReadAllAsync(cancellationToken);
        return docs
            .FirstOrDefault(r => string.Equals(r.TokenHash, tokenHash, StringComparison.Ordinal))?
            .ToDomain();
    }

    public async Task UpsertAsync(RefreshTokenRecord record, CancellationToken cancellationToken)
    {
        RefreshTokenDocument document = RefreshTokenDocument.FromDomain(record);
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

    public async Task RevokeFamilyAsync(
        string familyId,
        DateTimeOffset revokedAtUtc,
        CancellationToken cancellationToken)
    {
        await _store.MutateAsync(items =>
        {
            foreach (RefreshTokenDocument item in items)
            {
                if (string.Equals(item.FamilyId, familyId, StringComparison.Ordinal) && !item.RevokedAtUtc.HasValue)
                {
                    item.RevokedAtUtc = revokedAtUtc;
                }
            }
        }, cancellationToken);
    }
}
