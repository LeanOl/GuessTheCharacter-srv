using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GuessTheCharacter.Application.Abstractions.Security;
using GuessTheCharacter.Application.Abstractions.System;
using GuessTheCharacter.Application.Contracts;
using GuessTheCharacter.Domain.Entities;
using GuessTheCharacter.Domain.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace GuessTheCharacter.Tests;

public sealed class ApiIntegrationTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private const string AuthorizedOrigin = "http://localhost:5173";

    [Fact]
    public async Task FullOtpAuthAndGameLoop_WorksEndToEnd()
    {
        using TestApiFactory factory = new();
        HttpClient client = factory.CreateBrowserClient();

        HttpResponseMessage unauthResponse = await client.GetAsync("/api/game/sessions");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthResponse.StatusCode);

        HttpResponseMessage otpReq = await PostWithOriginAsync(
            client,
            "/api/auth/request-otp",
            new { email = "player@example.com" },
            csrfToken: null);
        Assert.Equal(HttpStatusCode.OK, otpReq.StatusCode);

        string capturedOtp = factory.EmailSender.GetLastCode("player@example.com");
        Assert.Equal(6, capturedOtp.Length);

        HttpResponseMessage verifyRes = await PostWithOriginAsync(
            client,
            "/api/auth/verify-otp",
            new { email = "player@example.com", code = capturedOtp, remainSignedIn = true },
            csrfToken: null);
        Assert.Equal(HttpStatusCode.OK, verifyRes.StatusCode);

        AuthSessionEnvelope? authPayload = await verifyRes.Content.ReadFromJsonAsync<AuthSessionEnvelope>(JsonOptions);
        Assert.NotNull(authPayload);
        Assert.False(authPayload.User.IsGuest);
        Assert.True(authPayload.User.RequiresUsernameSetup);
        string csrf = authPayload.CsrfToken;

        HttpResponseMessage missingCsrf = await PostWithOriginAsync(
            client,
            "/api/game/sessions",
            new { },
            csrfToken: null);
        Assert.Equal(HttpStatusCode.Forbidden, missingCsrf.StatusCode);

        HttpResponseMessage startRes = await PostWithOriginAsync(
            client,
            "/api/game/sessions",
            new { },
            csrfToken: csrf);
        Assert.Equal(HttpStatusCode.Created, startRes.StatusCode);
        string startJson = await startRes.Content.ReadAsStringAsync();
        Assert.DoesNotContain("secretCharacterId", startJson, StringComparison.OrdinalIgnoreCase);

        GameSessionDto? session = JsonSerializer.Deserialize<GameSessionDto>(startJson, JsonOptions);
        Assert.NotNull(session);
        Assert.Equal(GamePhase.AwaitingQuestion, session.Phase);
        Assert.Null(session.RevealedCharacterName);
        Assert.Null(session.RevealedCharacterFranchise);

        HttpResponseMessage askRes = await PostWithOriginAsync(
            client,
            $"/api/game/sessions/{session.SessionId}/questions",
            new { question = "Is this character from a video game?" },
            csrfToken: csrf);
        Assert.Equal(HttpStatusCode.OK, askRes.StatusCode);
        AskQuestionResultDto? askResult = await askRes.Content.ReadFromJsonAsync<AskQuestionResultDto>(JsonOptions);
        Assert.NotNull(askResult);
        Assert.Equal(GamePhase.AwaitingGuess, askResult.Phase);
        Assert.False(string.IsNullOrWhiteSpace(askResult.Answer));

        HttpResponseMessage invalidGuessRes = await PostWithOriginAsync(
            client,
            $"/api/game/sessions/{session.SessionId}/guesses",
            new { characterName = "NonExistentFakeCharacter999" },
            csrfToken: csrf);
        Assert.Equal(HttpStatusCode.BadRequest, invalidGuessRes.StatusCode);

        HttpResponseMessage wrongGuessRes = await PostWithOriginAsync(
            client,
            $"/api/game/sessions/{session.SessionId}/guesses",
            new { characterName = "Darth Vader" },
            csrfToken: csrf);
        Assert.Equal(HttpStatusCode.OK, wrongGuessRes.StatusCode);
        SubmitGuessResultDto? wrongGuess = await wrongGuessRes.Content.ReadFromJsonAsync<SubmitGuessResultDto>(JsonOptions);
        Assert.NotNull(wrongGuess);
        Assert.False(wrongGuess.IsCorrect);
        Assert.Equal(GamePhase.AwaitingQuestion, wrongGuess.Phase);

        HttpResponseMessage askSecond = await PostWithOriginAsync(
            client,
            $"/api/game/sessions/{session.SessionId}/questions",
            new { question = "Does this character wear red?", language = "es" },
            csrfToken: csrf);
        Assert.Equal(HttpStatusCode.OK, askSecond.StatusCode);
        AskQuestionResultDto? spanishAsk = await askSecond.Content.ReadFromJsonAsync<AskQuestionResultDto>(JsonOptions);
        Assert.NotNull(spanishAsk);
        Assert.Equal("es", spanishAsk.Language);
        Assert.Equal("Sí.", spanishAsk.Answer);

        HttpResponseMessage winningGuessRes = await PostWithOriginAsync(
            client,
            $"/api/game/sessions/{session.SessionId}/guesses",
            new { characterName = "Mario" },
            csrfToken: csrf);
        Assert.Equal(HttpStatusCode.OK, winningGuessRes.StatusCode);
        SubmitGuessResultDto? winningGuess = await winningGuessRes.Content.ReadFromJsonAsync<SubmitGuessResultDto>(JsonOptions);
        Assert.NotNull(winningGuess);
        Assert.True(winningGuess.IsCorrect);
        Assert.Equal(GameStatus.Won, winningGuess.Status);
        Assert.Equal("Mario", winningGuess.RevealedCharacterName);
        Assert.Equal("Super Mario", winningGuess.RevealedCharacterFranchise);

        HttpResponseMessage completedRes = await client.GetAsync($"/api/game/sessions/{session.SessionId}");
        Assert.Equal(HttpStatusCode.OK, completedRes.StatusCode);
        GameSessionDto? completedSession = await completedRes.Content.ReadFromJsonAsync<GameSessionDto>(JsonOptions);
        Assert.NotNull(completedSession);
        Assert.Equal("Mario", completedSession.RevealedCharacterName);
        Assert.Equal("Super Mario", completedSession.RevealedCharacterFranchise);
    }

    [Fact]
    public async Task GuestAccount_SharesRateLimitAcrossClients()
    {
        using TestApiFactory factory = new();
        HttpClient guestA = factory.CreateBrowserClient();
        HttpClient guestB = factory.CreateBrowserClient();

        string csrfA = await SignInGuestAsync(guestA);
        string csrfB = await SignInGuestAsync(guestB);

        GameSessionDto sessionA = await StartSessionAsync(guestA, csrfA);
        GameSessionDto sessionB = await StartSessionAsync(guestB, csrfB);

        for (int i = 0; i < 5; i++)
        {
            HttpResponseMessage askA = await PostWithOriginAsync(
                guestA,
                $"/api/game/sessions/{sessionA.SessionId}/questions",
                new { question = "Is this character human?" },
                csrfA);
            Assert.Equal(HttpStatusCode.OK, askA.StatusCode);
            await PostWithOriginAsync(guestA, $"/api/game/sessions/{sessionA.SessionId}/skip-guess", new { }, csrfA);

            HttpResponseMessage askB = await PostWithOriginAsync(
                guestB,
                $"/api/game/sessions/{sessionB.SessionId}/questions",
                new { question = "Is this character male?" },
                csrfB);
            Assert.Equal(HttpStatusCode.OK, askB.StatusCode);
            await PostWithOriginAsync(guestB, $"/api/game/sessions/{sessionB.SessionId}/skip-guess", new { }, csrfB);
        }

        HttpResponseMessage eleventhMessage = await PostWithOriginAsync(
            guestB,
            $"/api/game/sessions/{sessionB.SessionId}/questions",
            new { question = "Is this character from Nintendo?" },
            csrfB);
        Assert.Equal(HttpStatusCode.TooManyRequests, eleventhMessage.StatusCode);
    }

    [Fact]
    public async Task RefreshTokenRotation_WorksAndRejectsUnauthorizedOrigin()
    {
        using TestApiFactory factory = new();
        HttpClient client = factory.CreateBrowserClient();

        using HttpRequestMessage rogueRequest = new(HttpMethod.Post, "/api/auth/guest");
        rogueRequest.Headers.Add("Origin", "https://evil-site.example");
        HttpResponseMessage rogueResponse = await client.SendAsync(rogueRequest);
        Assert.Equal(HttpStatusCode.Forbidden, rogueResponse.StatusCode);

        string csrf = await SignInGuestAsync(client);
        HttpResponseMessage refreshRes = await PostWithOriginAsync(client, "/api/auth/refresh", new { }, csrf);
        Assert.Equal(HttpStatusCode.OK, refreshRes.StatusCode);
    }

    [Fact]
    public async Task CategoryFiltering_RestrictsSecretCharacterAndValidatesSelection()
    {
        using TestApiFactory factory = new();
        HttpClient client = factory.CreateBrowserClient();
        string csrf = await SignInGuestAsync(client);

        HttpResponseMessage categoriesRes = await client.GetAsync("/api/game/categories");
        Assert.Equal(HttpStatusCode.OK, categoriesRes.StatusCode);
        IReadOnlyList<CategorySummaryDto>? categories =
            await categoriesRes.Content.ReadFromJsonAsync<IReadOnlyList<CategorySummaryDto>>(JsonOptions);
        Assert.NotNull(categories);
        Assert.Equal(5, categories.Count);
        Dictionary<string, int> byName = categories.ToDictionary(c => c.Name, c => c.CharacterCount);
        Assert.True(byName["Anime Media"] >= 1000);
        Assert.True(byName["Western Media"] >= 800);
        Assert.True(byName["Video Games"] >= 700);
        Assert.True(byName["Comics & Superheroes"] >= 400);
        Assert.True(byName["Misc"] >= 250);
        int totalCharacters = categories.Sum(c => c.CharacterCount);
        Assert.True(totalCharacters >= 4000 && totalCharacters <= 5500);

        HttpResponseMessage emptySelection = await PostWithOriginAsync(
            client,
            "/api/game/sessions",
            new { categories = Array.Empty<string>() },
            csrf);
        Assert.Equal(HttpStatusCode.BadRequest, emptySelection.StatusCode);

        HttpResponseMessage invalidSelection = await PostWithOriginAsync(
            client,
            "/api/game/sessions",
            new { categories = new[] { "UnknownMediaType" } },
            csrf);
        Assert.Equal(HttpStatusCode.BadRequest, invalidSelection.StatusCode);

        HttpResponseMessage invalidLangSessionRes = await PostWithOriginAsync(
            client,
            "/api/game/sessions",
            new { categories = new[] { "Video Games" } },
            csrf);
        GameSessionDto? langSession = await invalidLangSessionRes.Content.ReadFromJsonAsync<GameSessionDto>(JsonOptions);
        Assert.NotNull(langSession);

        HttpResponseMessage unsupportedLang = await PostWithOriginAsync(
            client,
            $"/api/game/sessions/{langSession.SessionId}/questions",
            new { question = "Is this character human?", language = "klingon" },
            csrf);
        Assert.Equal(HttpStatusCode.BadRequest, unsupportedLang.StatusCode);

        HttpResponseMessage animeOnlyRes = await PostWithOriginAsync(
            client,
            "/api/game/sessions",
            new { categories = new[] { "Anime Media" } },
            csrf);
        Assert.Equal(HttpStatusCode.Created, animeOnlyRes.StatusCode);
        GameSessionDto? animeSession = await animeOnlyRes.Content.ReadFromJsonAsync<GameSessionDto>(JsonOptions);
        Assert.NotNull(animeSession);
        Assert.Single(animeSession.Categories);
        Assert.Equal("Anime Media", animeSession.Categories[0]);

        HttpResponseMessage giveUpRes = await PostWithOriginAsync(
            client,
            $"/api/game/sessions/{animeSession.SessionId}/give-up",
            new { },
            csrf);
        Assert.Equal(HttpStatusCode.OK, giveUpRes.StatusCode);
        GiveUpResultDto? revealed = await giveUpRes.Content.ReadFromJsonAsync<GiveUpResultDto>(JsonOptions);
        Assert.NotNull(revealed);
        Assert.NotEqual("Mario", revealed.RevealedCharacterName);
        Assert.False(string.IsNullOrWhiteSpace(revealed.RevealedCharacterFranchise));

        HttpResponseMessage rosterRes = await client.GetAsync("/api/game/characters");
        IReadOnlyList<CharacterSummaryDto>? roster =
            await rosterRes.Content.ReadFromJsonAsync<IReadOnlyList<CharacterSummaryDto>>(JsonOptions);
        Assert.NotNull(roster);
        Assert.True(roster.Count >= 4000 && roster.Count <= 5500);
        CharacterSummaryDto? matched = roster.FirstOrDefault(
            c => c.Name == revealed.RevealedCharacterName
                && c.Franchise == revealed.RevealedCharacterFranchise
                && c.Category == "Anime Media");
        Assert.NotNull(matched);
        Assert.False(string.IsNullOrWhiteSpace(matched.Franchise));

        CharacterSummaryDto? batmanJoker = roster.FirstOrDefault(
            c => c.Id == "joker" && c.Franchise == "Batman");
        CharacterSummaryDto? personaJoker = roster.FirstOrDefault(
            c => c.Name == "Joker" && c.Franchise == "Persona 5");
        CharacterSummaryDto? fireForceJoker = roster.FirstOrDefault(
            c => c.Name == "Joker" && c.Franchise == "Fire Force");
        Assert.NotNull(batmanJoker);
        Assert.NotNull(personaJoker);
        Assert.NotNull(fireForceJoker);
        Assert.NotEqual(batmanJoker.Id, personaJoker.Id);
        Assert.NotEqual(personaJoker.Id, fireForceJoker.Id);
    }

    private static async Task<string> SignInGuestAsync(HttpClient client)
    {
        HttpResponseMessage response = await PostWithOriginAsync(client, "/api/auth/guest", new { }, csrfToken: null);
        response.EnsureSuccessStatusCode();
        AuthSessionEnvelope? payload = await response.Content.ReadFromJsonAsync<AuthSessionEnvelope>(JsonOptions);
        return payload!.CsrfToken;
    }

    private static async Task<GameSessionDto> StartSessionAsync(HttpClient client, string csrfToken)
    {
        HttpResponseMessage response = await PostWithOriginAsync(client, "/api/game/sessions", new { }, csrfToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GameSessionDto>(JsonOptions))!;
    }

    private static Task<HttpResponseMessage> PostWithOriginAsync(
        HttpClient client,
        string path,
        object body,
        string? csrfToken)
    {
        HttpRequestMessage request = new(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("Origin", AuthorizedOrigin);
        if (!string.IsNullOrWhiteSpace(csrfToken))
        {
            request.Headers.Add("X-CSRF-Token", csrfToken);
        }

        return client.SendAsync(request);
    }

    private sealed record AuthSessionEnvelope(AuthenticatedUserDto User, string CsrfToken);

    private sealed class CapturingEmailSender : IEmailSender
    {
        private readonly ConcurrentDictionary<string, string> _codes = new(StringComparer.OrdinalIgnoreCase);

        public Task SendOtpEmailAsync(
            string recipientEmail,
            string oneTimeCode,
            int expiryMinutes,
            CancellationToken cancellationToken)
        {
            _codes[recipientEmail] = oneTimeCode;
            return Task.CompletedTask;
        }

        public string GetLastCode(string email) => _codes[email];
    }

    private sealed class FixedMarioSelector : IRandomCharacterSelector
    {
        public CharacterIndexEntry SelectRandom(IReadOnlyList<CharacterIndexEntry> candidates)
        {
            return candidates.FirstOrDefault(c => string.Equals(c.Id, "mario", StringComparison.Ordinal))
                ?? candidates[0];
        }
    }

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        public CapturingEmailSender EmailSender { get; } = new();

        public HttpClient CreateBrowserClient()
        {
            return CreateClient(new WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
                BaseAddress = new Uri("http://localhost")
            });
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "LocalFile",
                    ["Database:LocalDataDirectory"] = "",
                    ["Ai:Provider"] = "Stub",
                    ["Email:Provider"] = "Console",
                    ["Auth:JwtSigningKey"] = "integration-test-signing-key-with-at-least-32-bytes!",
                    ["Auth:RequireHttpsCookies"] = "false",
                    ["Auth:CookieSameSite"] = "Lax",
                    ["Auth:AllowedOrigins:0"] = AuthorizedOrigin
                });
            });

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(EmailSender);
                services.RemoveAll<IRandomCharacterSelector>();
                services.AddSingleton<IRandomCharacterSelector, FixedMarioSelector>();
            });
        }
    }
}
