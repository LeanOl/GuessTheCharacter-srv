namespace GuessTheCharacter.Domain.Entities;

public sealed class CharacterIndexEntry
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<string> Aliases { get; init; } = Array.Empty<string>();
    public string Franchise { get; init; } = string.Empty;
    public string Medium { get; init; } = string.Empty;

    public string DisplayLabel => string.IsNullOrWhiteSpace(Franchise)
        ? Name
        : $"{Name} ({Franchise})";

    public bool MatchesDisplayLabel(string candidateName)
    {
        if (string.IsNullOrWhiteSpace(candidateName))
        {
            return false;
        }

        string normalizedCandidate = NormalizeLabel(candidateName);
        if (string.Equals(NormalizeLabel(DisplayLabel), normalizedCandidate, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (string alias in Aliases)
        {
            string aliasLabel = string.IsNullOrWhiteSpace(Franchise) ? alias : $"{alias} ({Franchise})";
            if (string.Equals(NormalizeLabel(aliasLabel), normalizedCandidate, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public bool MatchesNameOrAlias(string candidateName)
    {
        if (string.IsNullOrWhiteSpace(candidateName))
        {
            return false;
        }

        string normalizedCandidate = NormalizeLabel(candidateName);
        if (string.Equals(NormalizeLabel(Name), normalizedCandidate, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (string alias in Aliases)
        {
            if (string.Equals(NormalizeLabel(alias), normalizedCandidate, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public bool MatchesGuess(string candidateName)
    {
        return MatchesDisplayLabel(candidateName) || MatchesNameOrAlias(candidateName);
    }

    private static string NormalizeLabel(string value)
    {
        return string.Join(' ', value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
