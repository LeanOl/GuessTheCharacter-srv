using System.Text.RegularExpressions;
using GuessTheCharacter.Application.Abstractions.Ai;

namespace GuessTheCharacter.Infrastructure.Ai;

public sealed partial class DeterministicStubAiCompletionClient : IAiCompletionClient
{
    private static readonly (string QuestionPattern, string[] PositiveProfileTerms, string[] NegativeProfileTerms)[] Rules =
    {
        (@"\b(female|woman|girl|princess|queen|witch|heroine)\b", new[] { "female", "woman", "heroine", "witch", "princess", "queen" }, new[] { "male " }),
        (@"\b(male|man|boy|guy|father|king)\b", new[] { "male ", "man ", "father", "swordsman", "boy" }, new[] { "female" }),
        (@"\b(video ?game|gamer|game)\b", new[] { "video game", "nintendo", "sega", "bungie", "sony", "platformer", "shooter" }, Array.Empty<string>()),
        (@"\b(anime|manga|japanese)\b", new[] { "anime", "manga", "shinobi", "saiyan", "taisho" }, Array.Empty<string>()),
        (@"\b(movie|film|cinema)\b", new[] { "film", "movie", "cinema", "cinematic" }, Array.Empty<string>()),
        (@"\b(book|novel|literature)\b", new[] { "book", "novel", "tolkien", "rowling", "doyle", "sapkowski" }, Array.Empty<string>()),
        (@"\b(tv|television|show|cartoon|series)\b", new[] { "television", "tv series", "nickelodeon", "animated" }, Array.Empty<string>()),
        (@"\b(comic|superhero|marvel|dc)\b", new[] { "superhero", "dc comics", "marvel comics", "supervillain" }, Array.Empty<string>()),
        (@"\b(human)\b", new[] { "species: human", "species: ordinary human", "species: genetically", "species: mutated human", "species: human " }, new[] { "non-human", "saiyan", "maia", "alien", "sea sponge", "hedgehog", "mouse-like" }),
        (@"\b(villain|evil|antagonist|bad guy)\b", new[] { "villain", "antagonist", "supervillain" }, new[] { "strictly heroic", "benevolent heroic", "wholesome comedic hero" }),
        (@"\b(hero|good guy|protagonist)\b", new[] { "heroic", "protagonist", "hero" }, new[] { "pure chaotic villain" }),
        (@"\b(magic|magical|wizard|witch|spells|wand)\b", new[] { "magic", "wizard", "witch", "spells", "wand", "cryokinetic" }, new[] { "no innate supernatural", "no natural biological superpowers", "no superpowers" }),
        (@"\b(sword|katana|blade|lightsaber)\b", new[] { "sword", "katana", "lightsaber", "blade", "glamdring", "swordsman" }, new[] { "does not use swords", "does not use weapons", "without weapons" }),
        (@"\b(fly|flight|flying)\b", new[] { "flight", "flying", "broomstick" }, Array.Empty<string>()),
        (@"\b(superpower|powers|superhuman)\b", new[] { "superhuman", "powers:", "abilities:", "force", "devil fruit", "chakra", "ki energy", "godlike" }, new[] { "no innate supernatural superpowers", "no superpowers", "no natural biological superpowers" }),
        (@"\b(space|alien|sci-fi|interstellar|galaxy)\b", new[] { "outer space", "alien", "extraterrestrial", "sci-fi", "interstellar", "galaxy" }, Array.Empty<string>()),
        (@"\b(fantasy|medieval|kingdom|castle)\b", new[] { "fantasy", "medieval", "kingdom", "hyrule", "middle-earth", "hogwarts" }, Array.Empty<string>()),
        (@"\b(armor|helmet|mask|cape)\b", new[] { "armor", "helmet", "cowl", "cape", "suit" }, Array.Empty<string>()),
        (@"\b(hat|cap)\b", new[] { "cap", "hat", "deerstalker", "straw hat", "pointed hat", "porkpie" }, Array.Empty<string>()),
        (@"\b(beard|mustache|facial hair)\b", new[] { "mustache", "beard", "goatee" }, Array.Empty<string>()),
        (@"\b(animal|creature|monster|non-human)\b", new[] { "non-human", "creature", "animal", "sponge", "hedgehog", "mouse-like", "alien" }, new[] { "species: ordinary human" }),
        (@"\b(rich|billionaire|wealth)\b", new[] { "billionaire", "wealth", "aristocrat" }, Array.Empty<string>()),
        (@"\b(orphan|parents died|parents murdered)\b", new[] { "orphaned", "murder of his parents", "murdered his parents", "slaughtered" }, Array.Empty<string>()),
        (@"\b(red|blue|green|yellow|black|white|purple|orange|gold)\b", Array.Empty<string>(), Array.Empty<string>())
    };

    public Task<AiCompletionResult> CompleteAsync(
        AiCompletionRequest request,
        CancellationToken cancellationToken)
    {
        string profile = ExtractProfileSection(request.StaticSystemPrompt).ToLowerInvariant();
        string languageName = ExtractReplyLanguage(request.UserMessage);
        string question = ExtractQuestionLine(request.UserMessage).ToLowerInvariant();

        string baseAnswer = EvaluateQuestionAgainstProfile(question, profile);
        string answer = LocalizeAnswer(baseAnswer, languageName);
        int estimatedPromptTokens = request.StaticSystemPrompt.Length / 4;
        return Task.FromResult(new AiCompletionResult(
            Content: answer,
            PromptTokens: estimatedPromptTokens,
            CachedPromptTokens: estimatedPromptTokens,
            CompletionTokens: Math.Max(1, answer.Length / 4)));
    }

    private static string ExtractReplyLanguage(string userMessage)
    {
        const string prefix = "Reply language:";
        int idx = userMessage.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return "English";
        }

        int start = idx + prefix.Length;
        int lineEnd = userMessage.IndexOf('\n', start);
        return (lineEnd >= 0 ? userMessage[start..lineEnd] : userMessage[start..]).Trim();
    }

    private static string ExtractQuestionLine(string userMessage)
    {
        const string prefix = "Player question:";
        int idx = userMessage.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        return idx >= 0 ? userMessage[(idx + prefix.Length)..].Trim() : userMessage;
    }

    private static string LocalizeAnswer(string baseAnswer, string languageName)
    {
        bool isYes = string.Equals(baseAnswer, "Yes.", StringComparison.Ordinal);
        bool isNo = string.Equals(baseAnswer, "No.", StringComparison.Ordinal);

        return languageName.ToLowerInvariant() switch
        {
            "spanish" => isYes ? "Sí." : isNo ? "No." : "Probablemente, aunque depende de la historia.",
            "portuguese" => isYes ? "Sim." : isNo ? "Não." : "Provavelmente, embora dependa da história.",
            "french" => isYes ? "Oui." : isNo ? "Non." : "Probablement, bien que cela dépende de l'histoire.",
            "german" => isYes ? "Ja." : isNo ? "Nein." : "Wahrscheinlich, wobei es auf die Geschichte ankommt.",
            "italian" => isYes ? "Sì." : isNo ? "No." : "Probabilmente, anche se dipende dalla storia.",
            "japanese" => isYes ? "はい。" : isNo ? "いいえ。" : "おそらくそうですが、作品によります。",
            "korean" => isYes ? "예." : isNo ? "아니요." : "아마 맞지만 이야기에 따라 다릅니다.",
            "simplified chinese" => isYes ? "是。" : isNo ? "不是。" : "大概是，但取决于具体剧情。",
            _ => baseAnswer
        };
    }

    private static string EvaluateQuestionAgainstProfile(string question, string profile)
    {
        Match colorMatch = ColorRegex().Match(question);
        if (colorMatch.Success)
        {
            string color = colorMatch.Value;
            return profile.Contains(color, StringComparison.Ordinal) ? "Yes." : "No.";
        }

        foreach ((string pattern, string[] positiveTerms, string[] negativeTerms) in Rules)
        {
            if (positiveTerms.Length == 0 || !Regex.IsMatch(question, pattern, RegexOptions.IgnoreCase))
            {
                continue;
            }

            bool hasPositive = positiveTerms.Any(term => profile.Contains(term, StringComparison.Ordinal));
            bool hasNegative = negativeTerms.Any(term => profile.Contains(term, StringComparison.Ordinal));

            if (hasPositive && !hasNegative)
            {
                return "Yes.";
            }

            if (hasNegative && !hasPositive)
            {
                return "No.";
            }

            if (hasPositive && hasNegative)
            {
                return "Partially, though it depends on the story arc or version.";
            }

            return "No.";
        }

        string[] meaningfulTokens = WordTokenRegex()
            .Matches(question)
            .Select(m => m.Value)
            .Where(token => token.Length >= 4 && !StopWords.Contains(token))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (meaningfulTokens.Length > 0)
        {
            int hits = meaningfulTokens.Count(token => profile.Contains(token, StringComparison.Ordinal));
            if (hits == meaningfulTokens.Length)
            {
                return "Yes.";
            }

            if (hits > 0)
            {
                return "Probably, though only in a specific part of their story.";
            }
        }

        return "No.";
    }

    private static string ExtractProfileSection(string systemPrompt)
    {
        const string marker = "[CHARACTER PROFILE]";
        int index = systemPrompt.IndexOf(marker, StringComparison.Ordinal);
        return index >= 0 ? systemPrompt[(index + marker.Length)..] : systemPrompt;
    }

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "player", "question", "character", "this", "that", "they", "them", "their",
        "does", "have", "from", "with", "into", "about", "wear", "wears", "known",
        "very", "more", "most", "some", "ever", "real", "fictional", "often", "usually"
    };

    [GeneratedRegex(@"\b(red|blue|green|yellow|black|white|purple|orange|gold|blond|brown)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ColorRegex();

    [GeneratedRegex(@"[a-z]+")]
    private static partial Regex WordTokenRegex();
}
