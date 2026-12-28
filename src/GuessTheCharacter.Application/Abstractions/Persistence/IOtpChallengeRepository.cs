using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Application.Abstractions.Persistence;

public interface IOtpChallengeRepository
{
    Task<OtpChallenge?> GetLatestByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);
    Task UpsertAsync(OtpChallenge challenge, CancellationToken cancellationToken);
}
