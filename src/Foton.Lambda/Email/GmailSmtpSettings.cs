using System.Text.Json;

namespace Foton.Lambda.Email;

internal sealed record GmailSmtpSettings(
    string Username,
    string AppPassword,
    string Recipient,
    string SenderName)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public static GmailSmtpSettings Parse(string secretValue)
    {
        if (string.IsNullOrWhiteSpace(secretValue))
        {
            throw new InvalidDataException("The Gmail SMTP secret is empty.");
        }

        GmailSmtpSecret? secret;

        try
        {
            secret = JsonSerializer.Deserialize<GmailSmtpSecret>(secretValue, JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The Gmail SMTP secret is not valid JSON.", exception);
        }

        var username = Required(secret?.Username, "username");
        var appPassword = string.Concat(
            Required(secret?.AppPassword, "appPassword").Where(character => !char.IsWhiteSpace(character)));
        var recipient = string.IsNullOrWhiteSpace(secret?.Recipient)
            ? username
            : secret.Recipient.Trim();
        var senderName = string.IsNullOrWhiteSpace(secret?.SenderName)
            ? "Higgs Energia"
            : secret.SenderName.Trim();

        return new GmailSmtpSettings(username, appPassword, recipient, senderName);
    }

    private static string Required(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException(
                $"The Gmail SMTP secret must contain a non-empty '{fieldName}' field.");
        }

        return value.Trim();
    }

    private sealed record GmailSmtpSecret(
        string? Username,
        string? AppPassword,
        string? Recipient,
        string? SenderName);
}
