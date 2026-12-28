using Azure;
using Azure.Communication.Email;
using GuessTheCharacter.Application.Abstractions.Security;
using GuessTheCharacter.Domain.Exceptions;
using GuessTheCharacter.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Infrastructure.Security;

public sealed class AzureCommunicationEmailSender : IEmailSender
{
    private readonly EmailClient _emailClient;
    private readonly string _senderAddress;

    public AzureCommunicationEmailSender(IOptions<EmailOptions> options)
    {
        EmailOptions config = options.Value;
        if (string.IsNullOrWhiteSpace(config.AcsConnectionString) || string.IsNullOrWhiteSpace(config.SenderAddress))
        {
            throw new InvalidOperationException(
                "Email:AcsConnectionString and Email:SenderAddress must be configured when using AzureCommunicationServices.");
        }

        _emailClient = new EmailClient(config.AcsConnectionString);
        _senderAddress = config.SenderAddress;
    }

    public async Task SendOtpEmailAsync(
        string recipientEmail,
        string oneTimeCode,
        int expiryMinutes,
        CancellationToken cancellationToken)
    {
        EmailContent content = new("Your Guess the Character login code")
        {
            PlainText = $"Your one-time sign-in code is: {oneTimeCode}\n\nThis code expires in {expiryMinutes} minutes. If you did not request it, you can ignore this email.",
            Html = $"<p>Your one-time sign-in code is:</p><h2 style=\"letter-spacing:4px;\">{oneTimeCode}</h2><p>This code expires in {expiryMinutes} minutes.</p>"
        };

        EmailMessage message = new(
            senderAddress: _senderAddress,
            recipientAddress: recipientEmail,
            content: content);

        try
        {
            await _emailClient.SendAsync(WaitUntil.Started, message, cancellationToken);
        }
        catch (RequestFailedException ex)
        {
            throw new DomainException(
                DomainErrorCode.ExternalServiceUnavailable,
                $"Could not send login code email: {ex.ErrorCode}");
        }
    }
}
