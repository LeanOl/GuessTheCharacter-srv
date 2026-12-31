namespace GuessTheCharacter.Domain.Entities;

public sealed class CharacterProfile
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<string> Aliases { get; init; } = Array.Empty<string>();
    public string Franchise { get; init; } = string.Empty;
    public string Medium { get; init; } = string.Empty;
    public string WikiSummary { get; init; } = string.Empty;

    public string DisplayLabel => string.IsNullOrWhiteSpace(Franchise)
        ? Name
        : $"{Name} ({Franchise})";

    public CharacterIndexEntry ToIndexEntry() => new()
    {
        Id = Id,
        Name = Name,
        Aliases = Aliases,
        Franchise = Franchise,
        Medium = Medium
    };

    public bool MatchesGuess(string candidateName)
    {
        return ToIndexEntry().MatchesGuess(candidateName);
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
}
