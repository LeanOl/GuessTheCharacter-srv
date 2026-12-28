namespace GuessTheCharacter.Infrastructure.Options;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string Provider { get; set; } = "Console";
    public string AcsConnectionString { get; set; } = string.Empty;
    public string SenderAddress { get; set; } = string.Empty;
}
