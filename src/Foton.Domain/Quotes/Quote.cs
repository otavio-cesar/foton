namespace Foton.Domain.Quotes;

public sealed class Quote
{
    private Quote()
    {
    }

    public Quote(
        string name,
        string phone,
        string email,
        string city,
        ElectricalSupplyType electricalSupplyType,
        PropertyType propertyType,
        string? message,
        string? postalCode,
        string? vehicleMake,
        string? vehicleModel)
    {
        Id = Guid.NewGuid();
        Name = Required(name, nameof(name));
        Phone = Required(phone, nameof(phone));
        Email = Required(email, nameof(email));
        City = Required(city, nameof(city));
        var legacyRequest = postalCode is null && vehicleMake is null && vehicleModel is null;
        PostalCode = legacyRequest ? string.Empty : NormalizePostalCode(postalCode!);
        VehicleMake = legacyRequest ? string.Empty : Required(vehicleMake!, nameof(vehicleMake));
        VehicleModel = legacyRequest ? string.Empty : Required(vehicleModel!, nameof(vehicleModel));
        if (VehicleMake.Length > 120 || VehicleModel.Length > 120)
            throw new ArgumentException("Vehicle make and model must be at most 120 characters.");
        ElectricalSupplyType = electricalSupplyType;
        PropertyType = propertyType;
        Message = message?.Trim() ?? string.Empty;
        Status = QuoteStatus.Received;
        CreatedAtUtc = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Phone { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string City { get; private set; } = string.Empty;
    public string PostalCode { get; private set; } = string.Empty;
    public string VehicleMake { get; private set; } = string.Empty;
    public string VehicleModel { get; private set; } = string.Empty;
    public ElectricalSupplyType ElectricalSupplyType { get; private set; }
    public PropertyType PropertyType { get; private set; }
    public string Message { get; private set; } = string.Empty;
    public QuoteStatus Status { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? AssistantNotifiedAtUtc { get; private set; }

    public void MarkAssistantNotified()
    {
        Status = QuoteStatus.AssistantNotified;
        AssistantNotifiedAtUtc = DateTimeOffset.UtcNow;
    }

    public void MarkAssistantFailed()
    {
        Status = QuoteStatus.AssistantFailed;
    }

    private static string NormalizePostalCode(string value)
    {
        var input = Required(value, nameof(PostalCode));
        if (!System.Text.RegularExpressions.Regex.IsMatch(input, @"^[0-9]{5}-?[0-9]{3}$"))
            throw new ArgumentException("CEP must contain eight digits.", nameof(PostalCode));
        return input.Replace("-", string.Empty);
    }

    private static string Required(string value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"{fieldName} is required.", fieldName);
        }

        return value.Trim();
    }
}
