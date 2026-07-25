namespace Foton.Lambda.Email;

internal interface IGmailSmtpSettingsProvider
{
    Task<GmailSmtpSettings> GetAsync(CancellationToken cancellationToken);
}
