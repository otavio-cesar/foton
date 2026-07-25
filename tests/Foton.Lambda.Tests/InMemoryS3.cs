using System.Net;
using System.Text;
using Amazon.S3;
using Amazon.S3.Model;
using Moq;

namespace Foton.Lambda.Tests;

internal sealed class InMemoryS3
{
    private readonly object sync = new();
    private readonly Dictionary<string, StoredObject> objects = new(StringComparer.Ordinal);
    private readonly List<StoredWrite> writes = [];
    private readonly Mock<IAmazonS3> client = new(MockBehavior.Strict);
    private int etagSequence;

    public InMemoryS3()
    {
        client
            .Setup(instance => instance.PutObjectAsync(
                It.IsAny<PutObjectRequest>(),
                It.IsAny<CancellationToken>()))
            .Returns((PutObjectRequest request, CancellationToken cancellationToken) =>
                PutObjectAsync(request, cancellationToken));

        client
            .Setup(instance => instance.GetObjectAsync(
                It.IsAny<GetObjectRequest>(),
                It.IsAny<CancellationToken>()))
            .Returns((GetObjectRequest request, CancellationToken cancellationToken) =>
                GetObjectAsync(request, cancellationToken));
    }

    public IAmazonS3 Client => client.Object;
    public int PutCount
    {
        get
        {
            lock (sync)
            {
                return writes.Count;
            }
        }
    }

    public int GetCount { get; private set; }

    public IReadOnlyDictionary<string, StoredObject> Objects
    {
        get
        {
            lock (sync)
            {
                return new Dictionary<string, StoredObject>(objects);
            }
        }
    }

    public IReadOnlyList<StoredWrite> Writes
    {
        get
        {
            lock (sync)
            {
                return writes.ToArray();
            }
        }
    }

    private async Task<PutObjectResponse> PutObjectAsync(
        PutObjectRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var reader = new StreamReader(
            request.InputStream,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true,
            bufferSize: 1024,
            leaveOpen: true);
        var body = await reader.ReadToEndAsync(cancellationToken);
        string etag;

        lock (sync)
        {
            var storageKey = StorageKey(request.BucketName, request.Key);

            if (request.IfNoneMatch == "*" && objects.ContainsKey(storageKey))
            {
                throw S3Exception(HttpStatusCode.PreconditionFailed);
            }

            if (!string.IsNullOrWhiteSpace(request.IfMatch) &&
                (!objects.TryGetValue(storageKey, out var matched) ||
                 !string.Equals(matched.ETag, request.IfMatch, StringComparison.Ordinal)))
            {
                throw S3Exception(HttpStatusCode.PreconditionFailed);
            }

            etag = $"\"etag-{++etagSequence}\"";
            objects[storageKey] = new StoredObject(
                request.BucketName,
                request.Key,
                body,
                etag,
                request.ContentType,
                request.ServerSideEncryptionMethod);
            writes.Add(new StoredWrite(
                request.Key,
                body,
                request.IfNoneMatch,
                request.IfMatch,
                etag));
        }

        return new PutObjectResponse
        {
            ETag = etag,
            HttpStatusCode = HttpStatusCode.OK
        };
    }

    private Task<GetObjectResponse> GetObjectAsync(
        GetObjectRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        StoredObject stored;

        lock (sync)
        {
            GetCount++;
            var storageKey = StorageKey(request.BucketName, request.Key);

            if (!objects.TryGetValue(storageKey, out var found))
            {
                throw S3Exception(HttpStatusCode.NotFound);
            }

            stored = found;
        }

        return Task.FromResult(new GetObjectResponse
        {
            BucketName = stored.BucketName,
            Key = stored.Key,
            ETag = stored.ETag,
            HttpStatusCode = HttpStatusCode.OK,
            ResponseStream = new MemoryStream(Encoding.UTF8.GetBytes(stored.Body))
        });
    }

    private static AmazonS3Exception S3Exception(HttpStatusCode statusCode)
    {
        return new AmazonS3Exception($"S3 returned {statusCode}.")
        {
            StatusCode = statusCode
        };
    }

    private static string StorageKey(string bucketName, string key)
    {
        return $"{bucketName}/{key}";
    }

    internal sealed record StoredObject(
        string BucketName,
        string Key,
        string Body,
        string ETag,
        string ContentType,
        ServerSideEncryptionMethod Encryption);

    internal sealed record StoredWrite(
        string Key,
        string Body,
        string? IfNoneMatch,
        string? IfMatch,
        string ResultETag);
}
