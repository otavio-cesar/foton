using Foton.Lambda.Email;

namespace Foton.Lambda.Tests;

public sealed class GmailSmtpSettingsTests
{
    [Fact]
    public void Parse_WithRequiredFieldsUsesSafeDefaults()
    {
        var settings = GmailSmtpSettings.Parse(
            """
            {
              "username": "notificacoes@gmail.com",
              "appPassword": "abcd efgh ijkl mnop"
            }
            """);

        Assert.Equal("notificacoes@gmail.com", settings.Username);
        Assert.Equal("abcdefghijklmnop", settings.AppPassword);
        Assert.Equal(settings.Username, settings.Recipient);
        Assert.Equal("Higgs Energia", settings.SenderName);
    }

    [Fact]
    public void Parse_WithOptionalFieldsUsesConfiguredValues()
    {
        var settings = GmailSmtpSettings.Parse(
            """
            {
              "username": "notificacoes@gmail.com",
              "appPassword": "abcdefghijklmnop",
              "recipient": "comercial@example.com",
              "senderName": "Higgs Comercial"
            }
            """);

        Assert.Equal("comercial@example.com", settings.Recipient);
        Assert.Equal("Higgs Comercial", settings.SenderName);
    }

    [Theory]
    [InlineData("""{"appPassword":"abcdefghijklmnop"}""", "username")]
    [InlineData("""{"username":"notificacoes@gmail.com"}""", "appPassword")]
    public void Parse_WithoutRequiredFieldFailsWithoutExposingSecret(
        string secretValue,
        string fieldName)
    {
        var exception = Assert.Throws<InvalidDataException>(
            () => GmailSmtpSettings.Parse(secretValue));

        Assert.Contains(fieldName, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("abcdefghijklmnop", exception.Message, StringComparison.Ordinal);
    }
}
