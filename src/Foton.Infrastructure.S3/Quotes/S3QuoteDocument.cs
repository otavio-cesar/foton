using Foton.Domain.Quotes;

namespace Foton.Infrastructure.S3.Quotes;

internal sealed record S3QuoteDocument(
    int SchemaVersion,
    Guid Id,
    DateTimeOffset CreatedAtUtc,
    S3QuoteRequestData Request,
    string Status,
    DateTimeOffset? AssistantNotifiedAtUtc,
    string IdempotencyKeyHash,
    string RequestHash)
{
    public const int CurrentSchemaVersion = 1;

    public static S3QuoteDocument FromQuote(Quote quote, QuotePersistenceContext context)
    {
        return new S3QuoteDocument(
            CurrentSchemaVersion,
            quote.Id,
            quote.CreatedAtUtc,
            new S3QuoteRequestData(
                quote.Name,
                quote.Phone,
                quote.Email,
                quote.City,
                ToContractValue(quote.ElectricalSupplyType),
                ToContractValue(quote.PropertyType),
                quote.Message,
                quote.PostalCode, quote.VehicleMake, quote.VehicleModel),
            quote.Status.ToString(),
            quote.AssistantNotifiedAtUtc,
            context.IdempotencyKeyHash,
            context.RequestHash);
    }

    private static string ToContractValue(ElectricalSupplyType value)
    {
        return value switch
        {
            ElectricalSupplyType.Monophasic110 => "monophasic-110",
            ElectricalSupplyType.Biphasic220 => "biphasic-220",
            ElectricalSupplyType.Triphasic => "triphasic",
            ElectricalSupplyType.SinglePhase380 => "single-phase-380",
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown electrical supply type.")
        };
    }

    private static string ToContractValue(PropertyType value)
    {
        return value switch
        {
            PropertyType.Residence => "residence",
            PropertyType.Condominium => "condominium",
            PropertyType.Commercial => "commercial",
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown property type.")
        };
    }
}

internal sealed record S3QuoteRequestData(
    string Name,
    string Phone,
    string Email,
    string City,
    string ElectricalSupplyType,
    string PropertyType,
    string Message,
    string? PostalCode,
    string? VehicleMake,
    string? VehicleModel);
