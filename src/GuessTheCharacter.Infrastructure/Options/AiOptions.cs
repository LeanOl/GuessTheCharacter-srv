namespace GuessTheCharacter.Infrastructure.Options;

public sealed class AiOptions
{
    public const string SectionName = "Ai";

    public string Provider { get; set; } = "Stub";
    public string Endpoint { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "DeepSeek-V3";
    public string ApiKeyHeaderName { get; set; } = "Authorization";
    public bool UseMaxCompletionTokens { get; set; } = true;
    public bool SendTemperature { get; set; } = false;
    public int TimeoutSeconds { get; set; } = 20;
}
