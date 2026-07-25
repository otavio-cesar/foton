using Foton.Application.Quotes;

namespace Foton.Infrastructure.S3.Quotes;

public sealed class QuoteAlreadyExistsException : Exception
{
    public QuoteAlreadyExistsException(CreateQuoteResponse response)
        : base("The quote was already created for this idempotency key.")
    {
        Response = response;
    }

    public CreateQuoteResponse Response { get; }
}

public sealed class QuoteIdempotencyConflictException : Exception
{
    public QuoteIdempotencyConflictException()
        : base("The idempotency key was already used with a different request.")
    {
    }
}
