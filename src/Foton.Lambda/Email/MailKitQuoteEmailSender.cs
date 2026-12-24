using System.Globalization;
using System.Text.Encodings.Web;
using Foton.Domain.Quotes;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Foton.Lambda.Email;

internal sealed class MailKitQuoteEmailSender : IQuoteEmailSender
{
    private const string SmtpHost = "smtp.gmail.com";
    private const int SmtpPort = 587;
    private const int TimeoutMilliseconds = 15_000;

    public async Task SendAsync(
        GmailSmtpSettings settings,
        Quote quote,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(quote);

        var message = BuildMessage(settings, quote);

        using var client = new SmtpClient
        {
            Timeout = TimeoutMilliseconds
        };

        await client.ConnectAsync(
            SmtpHost,
            SmtpPort,
            SecureSocketOptions.StartTls,
            cancellationToken);
        await client.AuthenticateAsync(
            settings.Username,
            settings.AppPassword,
            cancellationToken);
        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }

    internal static MimeMessage BuildMessage(GmailSmtpSettings settings, Quote quote)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.SenderName, settings.Username));
        message.To.Add(MailboxAddress.Parse(settings.Recipient));
        message.ReplyTo.Add(MailboxAddress.Parse(quote.Email));
        message.Subject = $"Novo pedido de orçamento — {quote.Name} — {quote.City}";

        var body = new BodyBuilder
        {
            TextBody = BuildTextBody(quote),
            HtmlBody = BuildHtmlBody(quote)
        };

        message.Body = body.ToMessageBody();
        return message;
    }

    private static string BuildTextBody(Quote quote)
    {
        return $"""
            Novo pedido de orçamento

            Nome: {quote.Name}
            Telefone: {quote.Phone}
            E-mail: {quote.Email}
            Cidade: {quote.City}
            CEP: {MessageOrDefault(quote.PostalCode)}
            Marca: {MessageOrDefault(quote.VehicleMake)}
            Modelo: {MessageOrDefault(quote.VehicleModel)}
            Tipo de imóvel: {PropertyTypeLabel(quote.PropertyType)}
            Fornecimento elétrico: {ElectricalSupplyTypeLabel(quote.ElectricalSupplyType)}
            Mensagem: {MessageOrDefault(quote.Message)}

            Código: {quote.Id}
            Recebido em: {quote.CreatedAtUtc.UtcDateTime.ToString("dd/MM/yyyy HH:mm 'UTC'", CultureInfo.InvariantCulture)}
            """;
    }

    private static string BuildHtmlBody(Quote quote)
    {
        Func<string, string> encode = HtmlEncoder.Default.Encode;

        return $"""
            <!doctype html>
            <html lang="pt-BR">
              <body style="font-family:Arial,sans-serif;color:#17212b;line-height:1.5">
                <h1 style="font-size:22px">Novo pedido de orçamento</h1>
                <table style="border-collapse:collapse">
                  <tr><th style="text-align:left;padding:6px 16px 6px 0">Nome</th><td>{encode(quote.Name)}</td></tr>
                  <tr><th style="text-align:left;padding:6px 16px 6px 0">Telefone</th><td>{encode(quote.Phone)}</td></tr>
                  <tr><th style="text-align:left;padding:6px 16px 6px 0">E-mail</th><td>{encode(quote.Email)}</td></tr>
                  <tr><th style="text-align:left;padding:6px 16px 6px 0">Cidade</th><td>{encode(quote.City)}</td></tr>
                  <tr><th style="text-align:left;padding:6px 16px 6px 0">CEP</th><td>{encode(MessageOrDefault(quote.PostalCode))}</td></tr>
                  <tr><th style="text-align:left;padding:6px 16px 6px 0">Marca</th><td>{encode(MessageOrDefault(quote.VehicleMake))}</td></tr>
                  <tr><th style="text-align:left;padding:6px 16px 6px 0">Modelo</th><td>{encode(MessageOrDefault(quote.VehicleModel))}</td></tr>
                  <tr><th style="text-align:left;padding:6px 16px 6px 0">Tipo de imóvel</th><td>{encode(PropertyTypeLabel(quote.PropertyType))}</td></tr>
                  <tr><th style="text-align:left;padding:6px 16px 6px 0">Fornecimento elétrico</th><td>{encode(ElectricalSupplyTypeLabel(quote.ElectricalSupplyType))}</td></tr>
                  <tr><th style="text-align:left;padding:6px 16px 6px 0">Mensagem</th><td>{encode(MessageOrDefault(quote.Message))}</td></tr>
                </table>
                <p style="color:#5f6b76;font-size:12px">
                  Código: {quote.Id}<br>
                  Recebido em: {quote.CreatedAtUtc.UtcDateTime.ToString("dd/MM/yyyy HH:mm 'UTC'", CultureInfo.InvariantCulture)}
                </p>
              </body>
            </html>
            """;
    }

    private static string MessageOrDefault(string message)
    {
        return string.IsNullOrWhiteSpace(message) ? "Não informada" : message;
    }

    private static string PropertyTypeLabel(PropertyType value)
    {
        return value switch
        {
            PropertyType.Residence => "Residência",
            PropertyType.Condominium => "Condomínio",
            PropertyType.Commercial => "Comercial",
            _ => "Não informado"
        };
    }

    private static string ElectricalSupplyTypeLabel(ElectricalSupplyType value)
    {
        return value switch
        {
            ElectricalSupplyType.Monophasic110 => "Monofásico 110 V",
            ElectricalSupplyType.Biphasic220 => "Bifásico 220 V",
            ElectricalSupplyType.Triphasic => "Trifásico",
            ElectricalSupplyType.SinglePhase380 => "Monofásico 380 V",
            _ => "Não informado"
        };
    }
}
