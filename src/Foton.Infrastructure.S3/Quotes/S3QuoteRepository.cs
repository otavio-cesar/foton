using System.Net;
using System.Text.Json;
using Amazon.S3;
using Amazon.S3.Model;
using Foton.Application.Quotes;
using Foton.Domain.Quotes;

namespace Foton.Infrastructure.S3.Quotes;

public sealed class S3QuoteRepository : IQuoteRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IAmazonS3 s3Client;
    private readonly S3QuoteRepositoryOptions options;
    private readonly QuotePersistenceContext persistenceContext;
    private readonly string objectKey;
    private Quote? pendingQuote;
    private string? reservationETag;
    private bool reserved;
    private bool persisted;

    public S3QuoteRepository(
        IAmazonS3 s3Client,
        S3QuoteRepositoryOptions options,
        QuotePersistenceContext persistenceContext)
    {
        ArgumentNullException.ThrowIfNull(s3Client);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(persistenceContext);

        options.Validate();

        this.s3Client = s3Client;
        this.options = options;
        this.persistenceContext = persistenceContext;
        objectKey = options.BuildObjectKey(persistenceContext.IdempotencyKeyHash);
    }

    public Task AddAsync(Quote quote, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(quote);
        cancellationToken.ThrowIfCancellationRequested();

        if (pendingQuote is not null)
        {
            throw new InvalidOperationException("This repository instance already contains a quote.");
        }

        pendingQuote = quote;
        return Task.CompletedTask;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        var quote = pendingQuote
            ?? throw new InvalidOperationException("No quote was added to this repository.");

        if (persisted)
        {
            return;
        }

        var document = S3QuoteDocument.FromQuote(quote, persistenceContext);

        if (!reserved)
        {
            try
            {
                reservationETag = await PutDocumentAsync(
                    document,
                    ifNoneMatch: "*",
                    ifMatch: null,
                    cancellationToken);
                reserved = true;
                persisted = quote.Status != QuoteStatus.Received;
            }
            catch (AmazonS3Exception exception) when (IsConditionalWriteFailure(exception))
            {
                var existing = await ReadExistingDocumentAsync(cancellationToken);

                if (existing is null)
                {
                    throw;
                }

                ThrowForExistingDocument(existing);
            }

            return;
        }

        if (quote.Status == QuoteStatus.Received)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(reservationETag))
        {
            throw new InvalidDataException(
                $"The reservation for quote document '{objectKey}' did not return an ETag.");
        }

        try
        {
            reservationETag = await PutDocumentAsync(
                document,
                ifNoneMatch: null,
                ifMatch: reservationETag,
                cancellationToken);
            persisted = true;
        }
        catch (AmazonS3Exception exception) when (IsConditionalWriteFailure(exception))
        {
            var existing = await ReadExistingDocumentAsync(cancellationToken);

            if (existing is null)
            {
                throw;
            }

            ThrowForExistingDocument(existing);
        }
    }

    private async Task<string> PutDocumentAsync(
        S3QuoteDocument document,
        string? ifNoneMatch,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        await using var content = new MemoryStream();
        await JsonSerializer.SerializeAsync(content, document, JsonOptions, cancellationToken);
        content.Position = 0;

        var request = new PutObjectRequest
        {
            BucketName = options.BucketName,
            Key = objectKey,
            InputStream = content,
            ContentType = "application/json",
            IfNoneMatch = ifNoneMatch,
            IfMatch = ifMatch,
            ServerSideEncryptionMethod = ServerSideEncryptionMethod.AES256
        };

        var response = await s3Client.PutObjectAsync(request, cancellationToken);

        if (string.IsNullOrWhiteSpace(response.ETag))
        {
            throw new InvalidDataException(
                $"S3 did not return an ETag for quote document '{objectKey}'.");
        }

        return response.ETag;
    }

    private async Task<S3QuoteDocument?> ReadExistingDocumentAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await s3Client.GetObjectAsync(
                new GetObjectRequest
                {
                    BucketName = options.BucketName,
                    Key = objectKey
                },
                cancellationToken);

            try
            {
                return await JsonSerializer.DeserializeAsync<S3QuoteDocument>(
                    response.ResponseStream,
                    JsonOptions,
                    cancellationToken);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException(
                    $"The existing quote document '{objectKey}' is not valid JSON.",
                    exception);
            }
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    private static bool IsConditionalWriteFailure(AmazonS3Exception exception)
    {
        return exception.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict;
    }

    private void ThrowForExistingDocument(S3QuoteDocument existing)
    {
        if (existing.Id == Guid.Empty ||
            string.IsNullOrWhiteSpace(existing.Status) ||
            !string.Equals(
                existing.IdempotencyKeyHash,
                persistenceContext.IdempotencyKeyHash,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException($"The existing quote document '{objectKey}' is invalid.");
        }

        if (!string.Equals(existing.RequestHash, persistenceContext.RequestHash, StringComparison.Ordinal))
        {
            throw new QuoteIdempotencyConflictException();
        }

        throw new QuoteAlreadyExistsException(new CreateQuoteResponse(existing.Id, existing.Status));
    }
}
