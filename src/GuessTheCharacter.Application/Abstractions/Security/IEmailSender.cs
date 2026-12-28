namespace GuessTheCharacter.Application.Abstractions.Security;

public interface IEmailSender
{
    Task SendOtpEmailAsync(
        string recipientEmail,
        string oneTimeCode,
        int expiryMinutes,
        CancellationToken cancellationToken);
}
