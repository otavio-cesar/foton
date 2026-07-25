using Foton.Domain.Quotes;

namespace Foton.Lambda.Email;

internal interface IQuoteEmailSender
{
    Task SendAsync(
        GmailSmtpSettings settings,
        Quote quote,
        CancellationToken cancellationToken);
}
