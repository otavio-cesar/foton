using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.Core;
using Foton.Application.Quotes;
using Moq;

namespace Foton.Lambda.Tests;

public sealed class FunctionTests
{
    private const string Origin = "https://higgsenergia.com.br";

    [Fact]
    public async Task PostQuote_Returns201AndPersistsQuote()
    {
        var storage = new InMemoryS3();
        var function = CreateFunction(storage);
        var body = ValidBody("Ada");
        var request = Request("POST", "/api/quotes", body, "logical-attempt-123");
        request.Headers[Function.ContentSha256HeaderName] = Sha256(body);
        request.Headers["Origin"] = Origin;

        var response = await function.FunctionHandler(request, Context());

        Assert.Equal(201, response.StatusCode);
        Assert.Equal(Origin, response.Headers["Access-Control-Allow-Origin"]);
        Assert.True(response.Headers.ContainsKey("Location"));
        Assert.Equal(2, storage.PutCount);

        using var responseBody = JsonDocument.Parse(response.Body);
        Assert.Equal(
            "AssistantNotified",
            responseBody.RootElement.GetProperty("status").GetString());
        Assert.Equal(
            responseBody.RootElement.GetProperty("id").GetGuid().ToString(),
            response.Headers["Location"].Split('/').Last());
    }

    [Fact]
    public async Task PostQuote_RepeatedRequestReturnsSameResponse()
    {
        var storage = new InMemoryS3();
        var function = CreateFunction(storage);
        var request = Request(
            "POST",
            "/api/quotes",
            ValidBody("Ada"),
            "logical-attempt-123");

        var original = await function.FunctionHandler(request, Context());
        var repeated = await function.FunctionHandler(request, Context());

        Assert.Equal(201, original.StatusCode);
        Assert.Equal(201, repeated.StatusCode);
        Assert.Equal(original.Body, repeated.Body);
        Assert.Equal(original.Headers["Location"], repeated.Headers["Location"]);
        Assert.Equal(2, storage.PutCount);
    }

    [Fact]
    public async Task PostQuote_WhenEmailFailsReturns201AndPersistsFailure()
    {
        var storage = new InMemoryS3();
        var notifier = new Mock<IVirtualAssistantNotifier>();
        notifier
            .Setup(value => value.NotifyNewQuoteAsync(
                It.IsAny<Foton.Domain.Quotes.Quote>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SMTP unavailable"));
        var function = new Function(
            storage.Client,
            "quotes-test",
            "quotes/",
            [Origin],
            notifier.Object);

        var response = await function.FunctionHandler(
            Request("POST", "/api/quotes", ValidBody("Ada"), "logical-attempt-123"),
            Context());

        Assert.Equal(201, response.StatusCode);
        Assert.Equal(2, storage.PutCount);

        using var responseBody = JsonDocument.Parse(response.Body);
        Assert.Equal(
            "AssistantFailed",
            responseBody.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task PostQuote_SameKeyWithDifferentBodyReturns409()
    {
        var storage = new InMemoryS3();
        var function = CreateFunction(storage);
        await function.FunctionHandler(
            Request("POST", "/api/quotes", ValidBody("Ada"), "logical-attempt-123"),
            Context());

        var response = await function.FunctionHandler(
            Request("POST", "/api/quotes", ValidBody("Grace"), "logical-attempt-123"),
            Context());

        Assert.Equal(409, response.StatusCode);
        Assert.Contains("different request", response.Body, StringComparison.Ordinal);
        Assert.Equal(2, storage.PutCount);
    }

    [Fact]
    public async Task PostQuote_WithoutIdempotencyKeyReturns400()
    {
        var storage = new InMemoryS3();
        var function = CreateFunction(storage);
        var request = Request("POST", "/api/quotes", ValidBody("Ada"), null);

        var response = await function.FunctionHandler(request, Context());

        Assert.Equal(400, response.StatusCode);
        Assert.Contains(Function.IdempotencyHeaderName, response.Body, StringComparison.Ordinal);
        Assert.Empty(storage.Objects);
    }

    [Fact]
    public async Task PostQuote_WithMismatchedContentHashReturns400()
    {
        var storage = new InMemoryS3();
        var function = CreateFunction(storage);
        var request = Request(
            "POST",
            "/api/quotes",
            ValidBody("Ada"),
            "logical-attempt-123");
        request.Headers[Function.ContentSha256HeaderName] = new string('0', 64);

        var response = await function.FunctionHandler(request, Context());

        Assert.Equal(400, response.StatusCode);
        Assert.Contains(Function.ContentSha256HeaderName, response.Body, StringComparison.Ordinal);
        Assert.Empty(storage.Objects);
    }

    [Theory]
    [InlineData("postalCode", "123")]
    [InlineData("postalCode", "")]
    [InlineData("vehicleMake", " ")]
    [InlineData("vehicleModel", " ")]
    public async Task PostQuote_InvalidNewFieldsAreRejected(string field, string value)
    {
        var storage = new InMemoryS3();
        var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(ValidBody("Ada"))!;
        data[field] = JsonSerializer.SerializeToElement(value);
        var response = await CreateFunction(storage).FunctionHandler(
            Request("POST", "/api/quotes", JsonSerializer.Serialize(data), "logical-attempt-123"), Context());
        Assert.Equal(400, response.StatusCode);
        Assert.Empty(storage.Objects);
    }

    [Fact]
    public async Task PostQuote_ChangedVehicleWithSameKeyReturnsConflict()
    {
        var storage = new InMemoryS3();
        var function = CreateFunction(storage);
        var body = ValidBody("Ada");
        await function.FunctionHandler(Request("POST", "/api/quotes", body, "logical-attempt-123"), Context());
        var changed = body.Replace("Dolphin Mini", "Dolphin");
        var response = await function.FunctionHandler(Request("POST", "/api/quotes", changed, "logical-attempt-123"), Context());
        Assert.Equal(409, response.StatusCode);
    }

    [Fact]
    public async Task PostQuote_LegacyFormRemainsAcceptedAndIdempotent()
    {
        var storage = new InMemoryS3();
        var function = CreateFunction(storage);
        var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(ValidBody("Ada"))!;
        data.Remove("postalCode"); data.Remove("vehicleMake"); data.Remove("vehicleModel");
        var request = Request("POST", "/api/quotes", JsonSerializer.Serialize(data), "legacy-attempt-123");
        var first = await function.FunctionHandler(request, Context());
        var retry = await function.FunctionHandler(request, Context());
        Assert.Equal(201, first.StatusCode);
        Assert.Equal(first.Body, retry.Body);
        Assert.Equal(2, storage.PutCount);
    }

    [Fact]
    public async Task PostQuote_PartialNewFieldsAreRejected()
    {
        var storage = new InMemoryS3();
        var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(ValidBody("Ada"))!;
        data.Remove("vehicleModel");
        var response = await CreateFunction(storage).FunctionHandler(
            Request("POST", "/api/quotes", JsonSerializer.Serialize(data), "partial-attempt-123"), Context());
        Assert.Equal(400, response.StatusCode);
        Assert.Empty(storage.Objects);
    }

    [Fact]
    public async Task GetHealth_ReturnsHealthy()
    {
        var function = CreateFunction(new InMemoryS3());

        var response = await function.FunctionHandler(
            Request("GET", "/health", null, null),
            Context());

        Assert.Equal(200, response.StatusCode);
        Assert.Equal("Healthy", response.Body);
        Assert.StartsWith("text/plain", response.Headers["Content-Type"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Options_ReturnsCorsContract()
    {
        var function = CreateFunction(new InMemoryS3());
        var request = Request("OPTIONS", "/api/quotes", null, null);
        request.Headers["origin"] = Origin;

        var response = await function.FunctionHandler(request, Context());

        Assert.Equal(204, response.StatusCode);
        Assert.Equal(Origin, response.Headers["Access-Control-Allow-Origin"]);
        Assert.Contains(Function.IdempotencyHeaderName, response.Headers["Access-Control-Allow-Headers"]);
        Assert.Contains(Function.ContentSha256HeaderName, response.Headers["Access-Control-Allow-Headers"]);
    }

    private static Function CreateFunction(InMemoryS3 storage)
    {
        var notifier = new Mock<IVirtualAssistantNotifier>();
        notifier
            .Setup(value => value.NotifyNewQuoteAsync(
                It.IsAny<Foton.Domain.Quotes.Quote>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        return new Function(
            storage.Client,
            "quotes-test",
            "quotes/",
            [Origin],
            notifier.Object);
    }

    private static ILambdaContext Context()
    {
        return Mock.Of<ILambdaContext>();
    }

    private static APIGatewayHttpApiV2ProxyRequest Request(
        string method,
        string path,
        string? body,
        string? idempotencyKey)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (idempotencyKey is not null)
        {
            headers[Function.IdempotencyHeaderName] = idempotencyKey;
        }

        return new APIGatewayHttpApiV2ProxyRequest
        {
            RawPath = path,
            Body = body,
            Headers = headers,
            RequestContext = new APIGatewayHttpApiV2ProxyRequest.ProxyRequestContext
            {
                Http = new APIGatewayHttpApiV2ProxyRequest.HttpDescription
                {
                    Method = method,
                    Path = path
                }
            }
        };
    }

    private static string ValidBody(string name)
    {
        return JsonSerializer.Serialize(new
        {
            name,
            phone = "+55 11 99999-9999",
            email = $"{name.ToLowerInvariant()}@example.com",
            city = "São Paulo",
            postalCode = "01001000",
            vehicleMake = "BYD",
            vehicleModel = "Dolphin Mini",
            electricalSupplyType = "biphasic-220",
            propertyType = "residence",
            message = "Instalação residencial"
        });
    }

    private static string Sha256(string value)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }
}
