using System.Text.Json;
using Foton.Application.Quotes;
using Foton.Domain.Quotes;
using Foton.Infrastructure.S3.Quotes;

namespace Foton.Lambda.Tests;

public sealed class S3QuoteRepositoryTests
{
    [Fact]
    public async Task ExecuteAsync_ReservesThenConditionallyUpdatesEncryptedDocument()
    {
        var storage = new InMemoryS3();
        var context = QuotePersistenceContext.Create("quote-key-123", """{"name":"Ada"}""");
        var repository = Repository(storage, context);
        var notifier = new CountingNotifier();
        var useCase = new CreateQuoteUseCase(repository, notifier);

        var response = await useCase.ExecuteAsync(ValidRequest(), CancellationToken.None);

        Assert.Equal(nameof(QuoteStatus.AssistantNotified), response.Status);
        Assert.Equal(1, notifier.CallCount);
        Assert.Equal(2, storage.PutCount);
        Assert.Equal(0, storage.GetCount);

        var writes = storage.Writes;
        Assert.Equal("*", writes[0].IfNoneMatch);
        Assert.Null(writes[0].IfMatch);
        Assert.Null(writes[1].IfNoneMatch);
        Assert.Equal(writes[0].ResultETag, writes[1].IfMatch);

        using (var reservation = JsonDocument.Parse(writes[0].Body))
        {
            Assert.Equal(
                nameof(QuoteStatus.Received),
                reservation.RootElement.GetProperty("status").GetString());
        }

        using (var finalWrite = JsonDocument.Parse(writes[1].Body))
        {
            Assert.Equal(
                nameof(QuoteStatus.AssistantNotified),
                finalWrite.RootElement.GetProperty("status").GetString());
        }

        var stored = Assert.Single(storage.Objects).Value;
        Assert.Equal(
            $"quotes/idempotent/{context.IdempotencyKeyHash}.json",
            stored.Key);
        Assert.Equal("application/json", stored.ContentType);
        Assert.Equal(Amazon.S3.ServerSideEncryptionMethod.AES256, stored.Encryption);

        using var document = JsonDocument.Parse(stored.Body);
        var root = document.RootElement;
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(response.Id, root.GetProperty("id").GetGuid());
        Assert.NotEqual(default, root.GetProperty("createdAtUtc").GetDateTimeOffset());
        Assert.Equal(response.Status, root.GetProperty("status").GetString());
        Assert.Equal(context.IdempotencyKeyHash, root.GetProperty("idempotencyKeyHash").GetString());
        Assert.Equal(context.RequestHash, root.GetProperty("requestHash").GetString());
        Assert.Equal("Ada", root.GetProperty("request").GetProperty("name").GetString());
        Assert.Equal("01001000", root.GetProperty("request").GetProperty("postalCode").GetString());
        Assert.Equal("BYD", root.GetProperty("request").GetProperty("vehicleMake").GetString());
        Assert.Equal("Dolphin Mini", root.GetProperty("request").GetProperty("vehicleModel").GetString());
    }

    [Fact]
    public async Task ExecuteAsync_RepeatedRequestReturnsOriginalResponseBeforeNotification()
    {
        var storage = new InMemoryS3();
        var context = QuotePersistenceContext.Create("quote-key-123", """{"name":"Ada"}""");
        var firstUseCase = new CreateQuoteUseCase(
            Repository(storage, context),
            new CountingNotifier());
        var original = await firstUseCase.ExecuteAsync(ValidRequest(), CancellationToken.None);
        var repeatedNotifier = new CountingNotifier();
        var repeatedUseCase = new CreateQuoteUseCase(
            Repository(storage, context),
            repeatedNotifier);

        var exception = await Assert.ThrowsAsync<QuoteAlreadyExistsException>(
            () => repeatedUseCase.ExecuteAsync(ValidRequest(), CancellationToken.None));

        Assert.Equal(original, exception.Response);
        Assert.Equal(0, repeatedNotifier.CallCount);
        Assert.Equal(2, storage.PutCount);
    }

    [Fact]
    public async Task ExecuteAsync_SameKeyWithDifferentRequestRaisesConflict()
    {
        var storage = new InMemoryS3();
        var firstContext = QuotePersistenceContext.Create(
            "quote-key-123",
            """{"name":"Ada"}""");
        var firstUseCase = new CreateQuoteUseCase(
            Repository(storage, firstContext),
            new CountingNotifier());
        await firstUseCase.ExecuteAsync(ValidRequest(), CancellationToken.None);
        var conflictingContext = QuotePersistenceContext.Create(
            "quote-key-123",
            """{"name":"Grace"}""");
        var conflictingNotifier = new CountingNotifier();
        var conflictingUseCase = new CreateQuoteUseCase(
            Repository(storage, conflictingContext),
            conflictingNotifier);

        await Assert.ThrowsAsync<QuoteIdempotencyConflictException>(
            () => conflictingUseCase.ExecuteAsync(
                ValidRequest() with { Name = "Grace" },
                CancellationToken.None));

        Assert.Equal(0, conflictingNotifier.CallCount);
        Assert.Equal(2, storage.PutCount);
    }

    [Fact]
    public async Task ExecuteAsync_ConcurrentSameKeyOnlyReservationOwnerNotifies()
    {
        var storage = new InMemoryS3();
        var context = QuotePersistenceContext.Create("quote-key-123", """{"name":"Ada"}""");
        var ownerNotifier = new BlockingNotifier();
        var ownerUseCase = new CreateQuoteUseCase(
            Repository(storage, context),
            ownerNotifier);
        var ownerTask = ownerUseCase.ExecuteAsync(ValidRequest(), CancellationToken.None);

        await ownerNotifier.Entered.WaitAsync(TimeSpan.FromSeconds(5));

        using (var reservation = JsonDocument.Parse(Assert.Single(storage.Objects).Value.Body))
        {
            Assert.Equal(
                nameof(QuoteStatus.Received),
                reservation.RootElement.GetProperty("status").GetString());
        }

        var concurrentNotifier = new CountingNotifier();
        var concurrentUseCase = new CreateQuoteUseCase(
            Repository(storage, context),
            concurrentNotifier);

        QuoteAlreadyExistsException concurrentResult;

        try
        {
            concurrentResult = await Assert.ThrowsAsync<QuoteAlreadyExistsException>(
                () => concurrentUseCase.ExecuteAsync(ValidRequest(), CancellationToken.None));
        }
        finally
        {
            ownerNotifier.Release();
        }

        var ownerResult = await ownerTask;

        Assert.Equal(nameof(QuoteStatus.Received), concurrentResult.Response.Status);
        Assert.Equal(ownerResult.Id, concurrentResult.Response.Id);
        Assert.Equal(nameof(QuoteStatus.AssistantNotified), ownerResult.Status);
        Assert.Equal(1, ownerNotifier.CallCount);
        Assert.Equal(0, concurrentNotifier.CallCount);
        Assert.Equal(2, storage.PutCount);

        using var finalDocument = JsonDocument.Parse(Assert.Single(storage.Objects).Value.Body);
        Assert.Equal(
            nameof(QuoteStatus.AssistantNotified),
            finalDocument.RootElement.GetProperty("status").GetString());
    }

    private static S3QuoteRepository Repository(
        InMemoryS3 storage,
        QuotePersistenceContext context)
    {
        return new S3QuoteRepository(
            storage.Client,
            new S3QuoteRepositoryOptions
            {
                BucketName = "quotes-test",
                Prefix = "/quotes/"
            },
            context);
    }

    private static CreateQuoteRequest ValidRequest()
    {
        return new CreateQuoteRequest(
            "Ada",
            "+55 11 99999-9999",
            "ada@example.com",
            "São Paulo",
            "biphasic-220",
            "residence",
            "Instalação residencial", "01001000", "BYD", "Dolphin Mini");
    }

    private sealed class CountingNotifier : IVirtualAssistantNotifier
    {
        public int CallCount { get; private set; }

        public Task NotifyNewQuoteAsync(Quote quote, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class BlockingNotifier : IVirtualAssistantNotifier
    {
        private readonly TaskCompletionSource entered =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource release =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int CallCount { get; private set; }
        public Task Entered => entered.Task;

        public async Task NotifyNewQuoteAsync(Quote quote, CancellationToken cancellationToken)
        {
            CallCount++;
            entered.TrySetResult();
            await release.Task.WaitAsync(cancellationToken);
        }

        public void Release()
        {
            release.TrySetResult();
        }
    }
}
