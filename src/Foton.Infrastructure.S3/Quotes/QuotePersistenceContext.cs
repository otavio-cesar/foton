using System.Security.Cryptography;
using System.Text;

namespace Foton.Infrastructure.S3.Quotes;

public sealed record QuotePersistenceContext
{
    private const int Sha256HexLength = 64;

    public QuotePersistenceContext(string idempotencyKeyHash, string requestHash)
    {
        IdempotencyKeyHash = ValidSha256(idempotencyKeyHash, nameof(idempotencyKeyHash));
        RequestHash = ValidSha256(requestHash, nameof(requestHash));
    }

    public string IdempotencyKeyHash { get; }
    public string RequestHash { get; }

    public static QuotePersistenceContext Create(string idempotencyKey, string canonicalRequest)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        ArgumentNullException.ThrowIfNull(canonicalRequest);

        return new QuotePersistenceContext(
            ComputeSha256(idempotencyKey),
            ComputeSha256(canonicalRequest));
    }

    public static string ComputeSha256(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }

    private static string ValidSha256(string value, string parameterName)
    {
        if (value.Length != Sha256HexLength || value.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new ArgumentException("The value must be a SHA-256 hexadecimal digest.", parameterName);
        }

        return value.ToLowerInvariant();
    }
}
