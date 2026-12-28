using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Application.Abstractions.Persistence;

public interface IUserRepository
{
    Task<UserAccount?> GetByIdAsync(string userId, CancellationToken cancellationToken);
    Task<UserAccount?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);
    Task<UserAccount?> GetByUsernameAsync(string username, CancellationToken cancellationToken);
    Task UpsertAsync(UserAccount user, CancellationToken cancellationToken);
}
