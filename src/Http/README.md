# Meadowlark.Foundation.Http

Typed HTTP clients for third-party sources, such as a public API or a website, that say who is asking and never repeat a
request the source refused.

```csharp
builder.Services.AddSourceClient<IPriceSource, HttpPriceSource>(new SourceClientOptions
{
    Product = "Orders",
    Contact = "orders@example.com",
    BaseAddress = new Uri("https://api.example.com/v1/"),
});
```

`HttpPriceSource` takes an `HttpClient` in its constructor. Where the contact differs by deployment, read it from the
service's own settings.

## What each request does

Every request sends a `User-Agent` such as `Orders/1.4.0 (orders@example.com)`, so the source's owner can reach you. A
failure of the source's, such as a 503, is retried a few times with a growing wait. A 4xx, such as a 429, is returned at
once, and a request that changes something is sent only once. `SourceClientOptions` sets the retries, waits and
timeouts.

A source that cannot be reached, or does not answer in time, throws `HttpRequestException`.

## Caches and rate limits

`AddSourceClient` returns the client's builder. A handler added to it runs for each attempt, so a rate limit counts
retries too.

```csharp
builder.Services.AddTransient<PriceRateLimitHandler>();
builder.Services.AddSourceClient<IPriceSource, HttpPriceSource>(options)
    .AddHttpMessageHandler<PriceRateLimitHandler>();
```

## Tests

`RecordedResponses` in `Meadowlark.Foundation.Platform.Testing` answers a client with responses kept in the repository.
