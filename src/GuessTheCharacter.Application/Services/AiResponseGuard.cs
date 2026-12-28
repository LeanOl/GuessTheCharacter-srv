using System.Text.RegularExpressions;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Domain.Policies;

namespace GuessTheCharacter.Application.Services;

public sealed partial class AiResponseGuard
{
    private const string SafeFallbackResponse = "I cannot answer that without giving too much away.";
    private const string EmptyFallbackResponse = "Unclear based on the character profile.";

    public string EnforceSafeOutput(
        string rawModelOutput,
        CharacterProfile secretCharacter,
        string normalizedLanguage = SupportedLanguages.DefaultCode)
    {
        if (string.IsNullOrWhiteSpace(rawModelOutput))
        {
            return GetEmptyFallback(normalizedLanguage);
        }

        string singleLine = MultiWhitespaceRegex().Replace(rawModelOutput, " ").Trim();
        singleLine = MarkdownArtifactsRegex().Replace(singleLine, string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(singleLine))
        {
            return GetEmptyFallback(normalizedLanguage);
        }

        if (ContainsForbiddenCharacterLeak(singleLine, secretCharacter))
        {
            return GetSafeFallback(normalizedLanguage);
        }

        if (singleLine.Length > GameRules.MaxAiResponseCharacters)
        {
            singleLine = TruncateCleanly(singleLine, GameRules.MaxAiResponseCharacters);
        }

        return singleLine;
    }

    private static string GetSafeFallback(string language) => language switch
    {
        "es" => "No puedo responder eso sin revelar demasiado.",
        "pt" => "Não posso responder a isso sem revelar demais.",
        "fr" => "Je ne peux pas répondre sans trop en révéler.",
        "de" => "Das kann ich nicht beantworten, ohne zu viel zu verraten.",
        "it" => "Non posso rispondere senza rivelare troppo.",
        "ja" => "ヒントになりすぎるため答えられません。",
        "ko" => "너무 많은 힌트가 될 수 있어 답할 수 없습니다.",
        "zh" => "为避免透露过多信息，我无法回答这个问题。",
        _ => SafeFallbackResponse
    };

    private static string GetEmptyFallback(string language) => language switch
    {
        "es" => "No queda claro según el perfil del personaje.",
        "pt" => "Não está claro com base no perfil do personagem.",
        "fr" => "Ce n'est pas clair d'après le profil du personnage.",
        "de" => "Aus dem Charakterprofil geht das nicht klar hervor.",
        "it" => "Non è chiaro dal profilo del personaggio.",
        "ja" => "プロフィールからははっきり分かりません。",
        "ko" => "캐릭터 정보만으로는 명확하지 않습니다.",
        "zh" => "根据角色资料无法明确判断。",
        _ => EmptyFallbackResponse
    };

    private static bool ContainsForbiddenCharacterLeak(string response, CharacterProfile secretCharacter)
    {
        foreach (string term in secretCharacter.GetForbiddenLeakTerms())
        {
            string pattern = $@"\b{Regex.Escape(term)}\b";
            if (Regex.IsMatch(response, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            {
                return true;
            }
        }

        return false;
    }

    private static string TruncateCleanly(string text, int maxLength)
    {
        int cutoff = maxLength - 3;
        int lastSpace = text.LastIndexOf(' ', Math.Min(cutoff, text.Length - 1));
        if (lastSpace > maxLength / 2)
        {
            return string.Concat(text.AsSpan(0, lastSpace).TrimEnd(".,;:"), "...");
        }

        return string.Concat(text.AsSpan(0, cutoff), "...");
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiWhitespaceRegex();

    [GeneratedRegex(@"[`*_#>\[\]]+")]
    private static partial Regex MarkdownArtifactsRegex();
}
