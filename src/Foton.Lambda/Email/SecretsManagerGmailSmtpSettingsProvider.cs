using System.Text;
using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;

namespace Foton.Lambda.Email;

internal sealed class SecretsManagerGmailSmtpSettingsProvider : IGmailSmtpSettingsProvider
{
    private readonly IAmazonSecretsManager secretsManager;
    private readonly string secretId;
    private readonly SemaphoreSlim sync = new(1, 1);
    private GmailSmtpSettings? cachedSettings;

    public SecretsManagerGmailSmtpSettingsProvider(
        IAmazonSecretsManager secretsManager,
        string secretId)
    {
        ArgumentNullException.ThrowIfNull(secretsManager);
        ArgumentException.ThrowIfNullOrWhiteSpace(secretId);

        this.secretsManager = secretsManager;
        this.secretId = secretId;
    }

    public async Task<GmailSmtpSettings> GetAsync(CancellationToken cancellationToken)
    {
        if (cachedSettings is not null)
        {
            return cachedSettings;
        }

        await sync.WaitAsync(cancellationToken);

        try
        {
            if (cachedSettings is not null)
            {
                return cachedSettings;
            }

            var response = await secretsManager.GetSecretValueAsync(
                new GetSecretValueRequest { SecretId = secretId },
                cancellationToken);
            var secretValue = response.SecretString;

            if (string.IsNullOrEmpty(secretValue) && response.SecretBinary is not null)
            {
                secretValue = Encoding.UTF8.GetString(response.SecretBinary.ToArray());
            }

            cachedSettings = GmailSmtpSettings.Parse(secretValue ?? string.Empty);
            return cachedSettings;
        }
        finally
        {
            sync.Release();
        }
    }
}
