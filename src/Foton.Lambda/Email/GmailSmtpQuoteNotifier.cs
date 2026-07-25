using Amazon.Lambda.Core;
using Foton.Application.Quotes;
using Foton.Domain.Quotes;

namespace Foton.Lambda.Email;

internal sealed class GmailSmtpQuoteNotifier : IVirtualAssistantNotifier
{
    private readonly IGmailSmtpSettingsProvider settingsProvider;
    private readonly IQuoteEmailSender emailSender;
    private readonly ILambdaLogger? logger;

    public GmailSmtpQuoteNotifier(
        IGmailSmtpSettingsProvider settingsProvider,
        IQuoteEmailSender emailSender,
        ILambdaLogger? logger)
    {
        ArgumentNullException.ThrowIfNull(settingsProvider);
        ArgumentNullException.ThrowIfNull(emailSender);

        this.settingsProvider = settingsProvider;
        this.emailSender = emailSender;
        this.logger = logger;
    }

    public async Task NotifyNewQuoteAsync(Quote quote, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(quote);

        try
        {
            var settings = await settingsProvider.GetAsync(cancellationToken);
            await emailSender.SendAsync(settings, quote, cancellationToken);
            logger?.LogLine($"Gmail SMTP notification sent for quote {quote.Id}.");
        }
        catch (Exception exception)
        {
            logger?.LogLine(
                $"Gmail SMTP notification failed for quote {quote.Id}: " +
                $"{exception.GetType().Name}.");
            throw;
        }
    }
}
