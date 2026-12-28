using GuessTheCharacter.Application.Abstractions.Security;
using Microsoft.Extensions.Logging;

namespace GuessTheCharacter.Infrastructure.Security;

public sealed class ConsoleEmailSender : IEmailSender
{
    private readonly ILogger<ConsoleEmailSender> _logger;

    public ConsoleEmailSender(ILogger<ConsoleEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendOtpEmailAsync(
        string recipientEmail,
        string oneTimeCode,
        int expiryMinutes,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "OTP login code for {RecipientEmail}: {OneTimeCode} (expires in {ExpiryMinutes} minutes)",
            recipientEmail,
            oneTimeCode,
            expiryMinutes);
        return Task.CompletedTask;
    }
}
