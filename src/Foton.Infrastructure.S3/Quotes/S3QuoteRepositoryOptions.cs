namespace Foton.Infrastructure.S3.Quotes;

public sealed class S3QuoteRepositoryOptions
{
    public required string BucketName { get; init; }
    public string Prefix { get; init; } = "quotes/";

    internal string BuildObjectKey(string idempotencyKeyHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKeyHash);

        var normalizedPrefix = Prefix.Trim().Trim('/');
        return string.IsNullOrEmpty(normalizedPrefix)
            ? $"idempotent/{idempotencyKeyHash}.json"
            : $"{normalizedPrefix}/idempotent/{idempotencyKeyHash}.json";
    }

    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(BucketName);
    }
}
