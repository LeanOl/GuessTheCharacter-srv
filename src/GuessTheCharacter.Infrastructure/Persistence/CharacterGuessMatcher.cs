using GuessTheCharacter.Domain.Entities;

namespace GuessTheCharacter.Infrastructure.Persistence;

internal static class CharacterGuessMatcher
{
    public static CharacterIndexEntry? Resolve(
        IReadOnlyList<CharacterIndexEntry> index,
        string candidateName,
        IReadOnlyCollection<string>? preferredCategories)
    {
        if (string.IsNullOrWhiteSpace(candidateName))
        {
            return null;
        }

        HashSet<string>? preferredSet = preferredCategories is { Count: > 0 }
            ? new HashSet<string>(preferredCategories, StringComparer.OrdinalIgnoreCase)
            : null;

        CharacterIndexEntry? exactDisplayAny = null;
        CharacterIndexEntry? namePreferred = null;
        CharacterIndexEntry? nameAny = null;

        foreach (CharacterIndexEntry entry in index)
        {
            bool inPreferred = preferredSet is null || preferredSet.Contains(entry.Medium);

            if (entry.MatchesDisplayLabel(candidateName))
            {
                if (inPreferred)
                {
                    return entry;
                }

                exactDisplayAny ??= entry;
                continue;
            }

            if (entry.MatchesNameOrAlias(candidateName))
            {
                if (inPreferred)
                {
                    namePreferred ??= entry;
                }
                else
                {
                    nameAny ??= entry;
                }
            }
        }

        return exactDisplayAny ?? namePreferred ?? nameAny;
    }
}
