namespace GuessTheCharacter.Domain.Entities;

public sealed class CharacterProfile
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<string> Aliases { get; init; } = Array.Empty<string>();
    public string Franchise { get; init; } = string.Empty;
    public string Medium { get; init; } = string.Empty;
    public string WikiSummary { get; init; } = string.Empty;

    public bool MatchesGuess(string candidateName)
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

    public IReadOnlyList<string> GetForbiddenLeakTerms()
    {
        HashSet<string> terms = new(StringComparer.OrdinalIgnoreCase);
        AddTermIfMeaningful(terms, Name);
        foreach (string alias in Aliases)
        {
            AddTermIfMeaningful(terms, alias);
        }

        return terms.ToArray();
    }

    private static void AddTermIfMeaningful(HashSet<string> terms, string value)
    {
        string trimmed = value.Trim();
        if (trimmed.Length >= 3)
        {
            terms.Add(trimmed);
        }
    }

    private static string NormalizeLabel(string value)
    {
        return string.Join(' ', value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
