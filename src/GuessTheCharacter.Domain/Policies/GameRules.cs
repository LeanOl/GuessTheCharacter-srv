namespace GuessTheCharacter.Domain.Policies;

public static class GameRules
{
    public const int MaxQuestionWords = 30;
    public const int MaxQuestionCharacters = 200;
    public const int MaxAiResponseCharacters = 140;
    public const int MaxMessagesPerMinutePerAccount = 10;
    public const int MaxOtpRequestsPerWindow = 5;
    public const int OtpRequestWindowMinutes = 15;
    public const int OtpExpiryMinutes = 10;
    public const int OtpMaxFailedAttempts = 5;
    public const int OtpCodeLength = 6;
    public const int AccessTokenLifetimeMinutes = 15;
    public const int PersistentSessionDays = 30;
    public const int NonPersistentSessionHours = 12;
    public const int GuestSessionTimeToLiveSeconds = 7200;
    public const int MaxUsernameLength = 24;
    public const int MinUsernameLength = 3;
    public const int MaxWikiSummaryCharacters = 80000;
    public const string GuestAccountId = "guest-shared-account";
    public const string GuestEmail = "guest@guessthecharacter.local";
    public const string GuestUsername = "Guest";
    public const string InitialBotGreeting = "I have picked a secret character. Ask me a yes-or-no question to start narrowing it down.";
}
