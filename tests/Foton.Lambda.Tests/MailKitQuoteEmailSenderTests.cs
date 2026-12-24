using System.Text.Encodings.Web;
using Foton.Domain.Quotes;
using Foton.Lambda.Email;
using MimeKit;

namespace Foton.Lambda.Tests;

public sealed class MailKitQuoteEmailSenderTests
{
    [Fact]
    public void BuildMessage_ContainsQuoteDataAndReplyTo()
    {
        var settings = new GmailSmtpSettings(
            "notificacoes@gmail.com",
            "abcdefghijklmnop",
            "comercial@example.com",
            "Higgs Energia");
        var quote = new Quote(
            "Ada Lovelace",
            "+55 11 99999-9999",
            "ada@example.com",
            "São Paulo",
            ElectricalSupplyType.Biphasic220,
            PropertyType.Residence,
            "Instalação residencial", "01001000", "BYD", "Dolphin Mini");

        var message = MailKitQuoteEmailSender.BuildMessage(settings, quote);

        Assert.Equal("notificacoes@gmail.com", ((MailboxAddress)message.From.Single()).Address);
        Assert.Equal("comercial@example.com", ((MailboxAddress)message.To.Single()).Address);
        Assert.Equal("ada@example.com", ((MailboxAddress)message.ReplyTo.Single()).Address);
        Assert.Contains("Ada Lovelace", message.Subject, StringComparison.Ordinal);
        Assert.Contains(
            HtmlEncoder.Default.Encode("São Paulo"),
            message.HtmlBody,
            StringComparison.Ordinal);
        Assert.Contains("01001000", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("Dolphin Mini", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("BYD", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("Bifásico 220 V", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("Instalação residencial", message.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildMessage_HtmlEncodesCustomerInput()
    {
        var settings = new GmailSmtpSettings(
            "notificacoes@gmail.com",
            "abcdefghijklmnop",
            "comercial@example.com",
            "Higgs Energia");
        var quote = new Quote(
            "<script>alert('x')</script>",
            "+55 11 99999-9999",
            "ada@example.com",
            "São Paulo",
            ElectricalSupplyType.Biphasic220,
            PropertyType.Residence,
            "<strong>mensagem</strong>", "01001000", "BYD", "Dolphin Mini");

        var message = MailKitQuoteEmailSender.BuildMessage(settings, quote);

        Assert.DoesNotContain("<script>", message.HtmlBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<strong>", message.HtmlBody, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;", message.HtmlBody, StringComparison.Ordinal);
    }
}
