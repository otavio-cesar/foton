using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.Core;
using Amazon.S3;
using Amazon.SecretsManager;
using Foton.Application.Quotes;
using Foton.Domain.Quotes;
using Foton.Lambda.Email;
using Foton.Infrastructure.S3.Quotes;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace Foton.Lambda;

public sealed class Function
{
    public const string Handler = "Foton.Lambda::Foton.Lambda.Function::FunctionHandler";
    public const string IdempotencyHeaderName = "Idempotency-Key";
    public const string ContentSha256HeaderName = "x-amz-content-sha256";

    private const string DefaultQuotePrefix = "quotes/";
    private const int MinimumIdempotencyKeyLength = 8;
    private const int MaximumIdempotencyKeyLength = 128;

    private static readonly JsonSerializerOptions HttpJsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] DefaultAllowedOrigins =
    [
        "https://higgsenergia.com.br",
        "https://www.higgsenergia.com.br"
    ];

    private readonly IAmazonS3 s3Client;
    private readonly S3QuoteRepositoryOptions repositoryOptions;
    private readonly HashSet<string> allowedOrigins;
    private readonly Func<ILambdaLogger?, IVirtualAssistantNotifier> notifierFactory;

    public Function()
        : this(
            new AmazonS3Client(),
            RequiredEnvironmentVariable("QUOTES_BUCKET_NAME"),
            Environment.GetEnvironmentVariable("QUOTES_PREFIX") ?? DefaultQuotePrefix,
            ParseAllowedOrigins(Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS")),
            CreateNotifierFactory())
    {
    }

    internal Function(
        IAmazonS3 s3Client,
        string bucketName,
        string prefix,
        IEnumerable<string> allowedOrigins,
        IVirtualAssistantNotifier notifier)
        : this(s3Client, bucketName, prefix, allowedOrigins, _ => notifier)
    {
        ArgumentNullException.ThrowIfNull(notifier);
    }

    private Function(
        IAmazonS3 s3Client,
        string bucketName,
        string prefix,
        IEnumerable<string> allowedOrigins,
        Func<ILambdaLogger?, IVirtualAssistantNotifier> notifierFactory)
    {
        ArgumentNullException.ThrowIfNull(s3Client);
        ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
        ArgumentNullException.ThrowIfNull(allowedOrigins);
        ArgumentNullException.ThrowIfNull(notifierFactory);

        this.s3Client = s3Client;
        repositoryOptions = new S3QuoteRepositoryOptions
        {
            BucketName = bucketName,
            Prefix = prefix
        };
        this.allowedOrigins = new HashSet<string>(
            allowedOrigins.Select(origin => origin.Trim()).Where(origin => origin.Length > 0),
            StringComparer.OrdinalIgnoreCase);
        this.notifierFactory = notifierFactory;
    }

    public async Task<APIGatewayHttpApiV2ProxyResponse> FunctionHandler(
        APIGatewayHttpApiV2ProxyRequest request,
        ILambdaContext context)
    {
        ArgumentNullException.ThrowIfNull(request);

        var method = request.RequestContext?.Http?.Method?.ToUpperInvariant() ?? string.Empty;
        var path = NormalizePath(request.RawPath ?? request.RequestContext?.Http?.Path);

        if (method == "OPTIONS")
        {
            return EmptyResponse(204, request, includePreflightHeaders: true);
        }

        if (path == "/health")
        {
            return method == "GET"
                ? TextResponse(200, "Healthy", request)
                : EmptyResponse(405, request, allow: "GET,OPTIONS");
        }

        if (path != "/api/quotes")
        {
            return JsonResponse(404, new { error = "Not found." }, request);
        }

        if (method != "POST")
        {
            return EmptyResponse(405, request, allow: "POST,OPTIONS");
        }

        return await CreateQuoteAsync(request, context);
    }

    private async Task<APIGatewayHttpApiV2ProxyResponse> CreateQuoteAsync(
        APIGatewayHttpApiV2ProxyRequest request,
        ILambdaContext context)
    {
        try
        {
            if (!TryGetHeader(request.Headers, IdempotencyHeaderName, out var idempotencyKey))
            {
                return JsonResponse(
                    400,
                    new { error = $"The {IdempotencyHeaderName} header is required." },
                    request);
            }

            idempotencyKey = ValidateIdempotencyKey(idempotencyKey);
            var decodedBody = DecodeBody(request);

            if (!ContentHashMatches(request.Headers, decodedBody.Bytes))
            {
                return JsonResponse(
                    400,
                    new { error = $"The {ContentSha256HeaderName} header does not match the request body." },
                    request);
            }

            var createRequest = JsonSerializer.Deserialize<CreateQuoteRequest>(
                decodedBody.Text,
                HttpJsonOptions);

            if (createRequest is null)
            {
                return JsonResponse(400, new { error = "Invalid request body." }, request);
            }

            ValidateRequiredValues(createRequest);

            var canonicalRequest = Canonicalize(createRequest);
            var persistenceContext = QuotePersistenceContext.Create(
                idempotencyKey,
                canonicalRequest);
            var repository = new S3QuoteRepository(
                s3Client,
                repositoryOptions,
                persistenceContext);
            var notifier = notifierFactory(context?.Logger);
            var useCase = new CreateQuoteUseCase(repository, notifier);

            CreateQuoteResponse response;

            try
            {
                response = await useCase.ExecuteAsync(createRequest, CancellationToken.None);
            }
            catch (QuoteAlreadyExistsException exception)
            {
                response = exception.Response;
            }

            return CreatedResponse(response, request);
        }
        catch (QuoteIdempotencyConflictException exception)
        {
            context?.Logger?.LogLine(
                $"Idempotency conflict for request {context?.AwsRequestId ?? "unknown"}: {exception.Message}");
            return JsonResponse(409, new { error = exception.Message }, request);
        }
        catch (ArgumentException exception)
        {
            return JsonResponse(400, new { error = exception.Message }, request);
        }
        catch (JsonException)
        {
            return JsonResponse(400, new { error = "Invalid request body." }, request);
        }
        catch (FormatException)
        {
            return JsonResponse(400, new { error = "Invalid request body." }, request);
        }
        catch (Exception exception)
        {
            context?.Logger?.LogLine(
                $"Unhandled quote request failure for {context?.AwsRequestId ?? "unknown"}: {exception}");
            return JsonResponse(500, new { error = "Unable to create the quote." }, request);
        }
    }

    private APIGatewayHttpApiV2ProxyResponse CreatedResponse(
        CreateQuoteResponse response,
        APIGatewayHttpApiV2ProxyRequest request)
    {
        return JsonResponse(
            201,
            response,
            request,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Location"] = $"/api/quotes/{response.Id}"
            });
    }

    private APIGatewayHttpApiV2ProxyResponse JsonResponse(
        int statusCode,
        object value,
        APIGatewayHttpApiV2ProxyRequest request,
        IDictionary<string, string>? additionalHeaders = null)
    {
        var headers = ResponseHeaders(request, "application/json; charset=utf-8");

        if (additionalHeaders is not null)
        {
            foreach (var header in additionalHeaders)
            {
                headers[header.Key] = header.Value;
            }
        }

        return new APIGatewayHttpApiV2ProxyResponse
        {
            StatusCode = statusCode,
            Headers = headers,
            Body = JsonSerializer.Serialize(value, HttpJsonOptions)
        };
    }

    private APIGatewayHttpApiV2ProxyResponse TextResponse(
        int statusCode,
        string body,
        APIGatewayHttpApiV2ProxyRequest request)
    {
        return new APIGatewayHttpApiV2ProxyResponse
        {
            StatusCode = statusCode,
            Headers = ResponseHeaders(request, "text/plain; charset=utf-8"),
            Body = body
        };
    }

    private APIGatewayHttpApiV2ProxyResponse EmptyResponse(
        int statusCode,
        APIGatewayHttpApiV2ProxyRequest request,
        bool includePreflightHeaders = false,
        string? allow = null)
    {
        var headers = ResponseHeaders(request, null);

        if (includePreflightHeaders)
        {
            headers["Access-Control-Allow-Methods"] = "GET,POST,OPTIONS";
            headers["Access-Control-Allow-Headers"] =
                $"Content-Type,{IdempotencyHeaderName},{ContentSha256HeaderName}";
            headers["Access-Control-Max-Age"] = "600";
        }

        if (!string.IsNullOrWhiteSpace(allow))
        {
            headers["Allow"] = allow;
        }

        return new APIGatewayHttpApiV2ProxyResponse
        {
            StatusCode = statusCode,
            Headers = headers,
            Body = string.Empty
        };
    }

    private Dictionary<string, string> ResponseHeaders(
        APIGatewayHttpApiV2ProxyRequest request,
        string? contentType)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Cache-Control"] = "no-store"
        };

        if (!string.IsNullOrWhiteSpace(contentType))
        {
            headers["Content-Type"] = contentType;
        }

        if (TryGetHeader(request.Headers, "Origin", out var origin) && IsOriginAllowed(origin))
        {
            headers["Access-Control-Allow-Origin"] = origin;
            headers["Vary"] = "Origin";
        }

        return headers;
    }

    private bool IsOriginAllowed(string origin)
    {
        return allowedOrigins.Contains("*") || allowedOrigins.Contains(origin);
    }

    private static (string Text, byte[] Bytes) DecodeBody(APIGatewayHttpApiV2ProxyRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Body))
        {
            throw new FormatException("The request body is empty.");
        }

        var bytes = request.IsBase64Encoded
            ? Convert.FromBase64String(request.Body)
            : Encoding.UTF8.GetBytes(request.Body);

        return (Encoding.UTF8.GetString(bytes), bytes);
    }

    private static bool ContentHashMatches(
        IDictionary<string, string>? headers,
        byte[] bodyBytes)
    {
        if (!TryGetHeader(headers, ContentSha256HeaderName, out var suppliedHash))
        {
            return true;
        }

        var computedHash = Convert.ToHexStringLower(SHA256.HashData(bodyBytes));
        return string.Equals(suppliedHash.Trim(), computedHash, StringComparison.OrdinalIgnoreCase);
    }

    private static string ValidateIdempotencyKey(string value)
    {
        var key = value.Trim();

        if (key.Length is < MinimumIdempotencyKeyLength or > MaximumIdempotencyKeyLength)
        {
            throw new ArgumentException(
                $"The {IdempotencyHeaderName} header must contain between " +
                $"{MinimumIdempotencyKeyLength} and {MaximumIdempotencyKeyLength} characters.");
        }

        if (key.Any(character =>
                !char.IsAsciiLetterOrDigit(character) &&
                character is not '.' and not '_' and not ':' and not '-'))
        {
            throw new ArgumentException(
                $"The {IdempotencyHeaderName} header contains invalid characters.");
        }

        return key;
    }

    private static void ValidateRequiredValues(CreateQuoteRequest request)
    {
        if (request.Name is null)
        {
            throw new ArgumentException("name is required.", "name");
        }

        if (request.Phone is null)
        {
            throw new ArgumentException("phone is required.", "phone");
        }

        if (request.Email is null)
        {
            throw new ArgumentException("email is required.", "email");
        }

        if (request.City is null)
        {
            throw new ArgumentException("city is required.", "city");
        }

        if ((request.PostalCode is not null || request.VehicleMake is not null || request.VehicleModel is not null) &&
            (string.IsNullOrWhiteSpace(request.PostalCode) || string.IsNullOrWhiteSpace(request.VehicleMake) || string.IsNullOrWhiteSpace(request.VehicleModel)))
        {
            throw new ArgumentException("postalCode, vehicleMake and vehicleModel are required.");
        }

        if (request.ElectricalSupplyType is null)
        {
            throw new ArgumentException("Invalid electrical supply type.", "value");
        }

        if (request.PropertyType is null)
        {
            throw new ArgumentException("Invalid property type.", "value");
        }
    }

    private static string Canonicalize(CreateQuoteRequest request)
    {
        if (request.PostalCode is null && request.VehicleMake is null && request.VehicleModel is null)
        {
            // Preserve the original hash for retries from already-open older forms.
            return JsonSerializer.Serialize(new {
                name = request.Name.Trim(), phone = request.Phone.Trim(), email = request.Email.Trim(),
                city = request.City.Trim(), electricalSupplyType = request.ElectricalSupplyType.Trim().ToLowerInvariant(),
                propertyType = request.PropertyType.Trim().ToLowerInvariant(), message = request.Message?.Trim() ?? string.Empty
            }, HttpJsonOptions);
        }

        var canonical = new CanonicalQuoteRequest(
            request.Name.Trim(),
            request.Phone.Trim(),
            request.Email.Trim(),
            request.City.Trim(),
            request.ElectricalSupplyType.Trim().ToLowerInvariant(),
            request.PropertyType.Trim().ToLowerInvariant(),
            request.Message?.Trim() ?? string.Empty,
            request.PostalCode!.Trim().Replace("-", string.Empty),
            request.VehicleMake!.Trim(),
            request.VehicleModel!.Trim());

        return JsonSerializer.Serialize(canonical, HttpJsonOptions);
    }

    private static bool TryGetHeader(
        IDictionary<string, string>? headers,
        string name,
        out string value)
    {
        if (headers is not null)
        {
            foreach (var header in headers)
            {
                if (string.Equals(header.Key, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = header.Value;
                    return !string.IsNullOrWhiteSpace(value);
                }
            }
        }

        value = string.Empty;
        return false;
    }

    private static string NormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "/";
        }

        var normalized = path.Trim();
        return normalized.Length > 1 ? normalized.TrimEnd('/') : normalized;
    }

    private static string RequiredEnvironmentVariable(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"Environment variable '{name}' is required.");
        }

        return value;
    }

    private static IEnumerable<string> ParseAllowedOrigins(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? DefaultAllowedOrigins
            : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static Func<ILambdaLogger?, IVirtualAssistantNotifier> CreateNotifierFactory()
    {
        var secretId = RequiredEnvironmentVariable("GMAIL_SMTP_SECRET_ID");
        var settingsProvider = new SecretsManagerGmailSmtpSettingsProvider(
            new AmazonSecretsManagerClient(),
            secretId);
        var emailSender = new MailKitQuoteEmailSender();

        return logger => new GmailSmtpQuoteNotifier(settingsProvider, emailSender, logger);
    }

    private sealed record CanonicalQuoteRequest(
        string Name,
        string Phone,
        string Email,
        string City,
        string ElectricalSupplyType,
        string PropertyType,
        string Message,
        string PostalCode,
        string VehicleMake,
        string VehicleModel);

}
