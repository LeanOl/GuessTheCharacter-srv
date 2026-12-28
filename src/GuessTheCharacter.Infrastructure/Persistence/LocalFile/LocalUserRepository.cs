using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Infrastructure.Options;
using GuessTheCharacter.Infrastructure.Persistence.Cosmos;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Infrastructure.Persistence.LocalFile;

internal sealed class LocalUserRepository : IUserRepository
{
    private readonly LocalJsonCollection<UserDocument> _store;

    public LocalUserRepository(IOptions<DatabaseOptions> options)
    {
        _store = new LocalJsonCollection<UserDocument>(options, "users.json");
    }

    public async Task<UserAccount?> GetByIdAsync(string userId, CancellationToken cancellationToken)
    {
        IReadOnlyList<UserDocument> docs = await _store.ReadAllAsync(cancellationToken);
        return docs.FirstOrDefault(u => string.Equals(u.Id, userId, StringComparison.Ordinal))?.ToDomain();
    }

    public async Task<UserAccount?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        IReadOnlyList<UserDocument> docs = await _store.ReadAllAsync(cancellationToken);
        return docs.FirstOrDefault(u => string.Equals(u.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase))?.ToDomain();
    }

    public async Task<UserAccount?> GetByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        string target = username.Trim().ToLowerInvariant();
        IReadOnlyList<UserDocument> docs = await _store.ReadAllAsync(cancellationToken);
        return docs.FirstOrDefault(u => string.Equals(u.UsernameLower, target, StringComparison.Ordinal))?.ToDomain();
    }

    public async Task UpsertAsync(UserAccount user, CancellationToken cancellationToken)
    {
        UserDocument document = UserDocument.FromDomain(user);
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
