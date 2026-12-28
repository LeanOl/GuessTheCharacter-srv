using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Domain.Enums;
using GuessTheCharacter.Infrastructure.Options;
using GuessTheCharacter.Infrastructure.Persistence.Cosmos;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Infrastructure.Persistence.LocalFile;

internal sealed class LocalGameSessionRepository : IGameSessionRepository
{
    private readonly LocalJsonCollection<GameSessionDocument> _store;

    public LocalGameSessionRepository(IOptions<DatabaseOptions> options)
    {
        _store = new LocalJsonCollection<GameSessionDocument>(options, "sessions.json");
    }

    public async Task<GameSession?> GetByIdAsync(string sessionId, string userId, CancellationToken cancellationToken)
    {
        IReadOnlyList<GameSessionDocument> docs = await _store.ReadAllAsync(cancellationToken);
        return docs.FirstOrDefault(s =>
            string.Equals(s.Id, sessionId, StringComparison.Ordinal) &&
            string.Equals(s.UserId, userId, StringComparison.Ordinal))?.ToDomain();
    }

    public async Task<IReadOnlyList<GameSession>> GetActiveByUserIdAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<GameSessionDocument> docs = await _store.ReadAllAsync(cancellationToken);
        return docs
            .Where(s => string.Equals(s.UserId, userId, StringComparison.Ordinal) && s.Status == GameStatus.Active)
            .Select(s => s.ToDomain())
            .ToArray();
    }

    public async Task UpsertAsync(GameSession session, CancellationToken cancellationToken)
    {
        GameSessionDocument document = GameSessionDocument.FromDomain(session);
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
