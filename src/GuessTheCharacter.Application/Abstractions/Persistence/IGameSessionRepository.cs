using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Application.Abstractions.Persistence;

public interface IGameSessionRepository
{
    Task<GameSession?> GetByIdAsync(string sessionId, string userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<GameSession>> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken);
    Task UpsertAsync(GameSession session, CancellationToken cancellationToken);
}
