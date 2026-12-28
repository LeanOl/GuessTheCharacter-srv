using GuessTheCharacter.Domain.Exceptions;

namespace GuessTheCharacter.Domain.Policies;

public static class SupportedLanguages
{
    private static readonly Dictionary<string, string> AllowedLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = "English",
        ["es"] = "Spanish",
        ["pt"] = "Portuguese",
        ["fr"] = "French",
        ["de"] = "German",
        ["it"] = "Italian",
        ["ja"] = "Japanese",
        ["ko"] = "Korean",
        ["zh"] = "Simplified Chinese"
    };

    public const string DefaultCode = "en";

    public static IReadOnlyCollection<string> Codes => AllowedLanguages.Keys;

    public static string ResolveAndValidate(string? rawLanguage)
    {
        if (string.IsNullOrWhiteSpace(rawLanguage))
        {
            return DefaultCode;
        }

        string normalized = rawLanguage.Trim().ToLowerInvariant();
        if (!AllowedLanguages.ContainsKey(normalized))
        {
            throw new DomainException(
                DomainErrorCode.InvalidInput,
                $"Language '{rawLanguage.Trim()}' is not supported.");
        }

        return normalized;
    }

    public static string GetLanguageName(string normalizedCode)
    {
        return AllowedLanguages.TryGetValue(normalizedCode, out string? name)
            ? name
            : AllowedLanguages[DefaultCode];
    }
}
