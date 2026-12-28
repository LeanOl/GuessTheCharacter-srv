using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Application.Abstractions.Persistence;

public interface IRefreshTokenRepository
{
    Task<RefreshTokenRecord?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);
    Task UpsertAsync(RefreshTokenRecord record, CancellationToken cancellationToken);
    Task RevokeFamilyAsync(string familyId, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken);
}
