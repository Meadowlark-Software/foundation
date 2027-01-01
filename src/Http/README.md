# Meadowlark.Foundation.Http

Use this package to call third-party sources, such as a public API or a website, through typed HTTP clients that
identify your application, retry temporary failures, and limit how long a source takes and how much it sends.

```csharp
builder.Services.AddSourceClient<IPriceSource, HttpPriceSource>(new SourceClientOptions
{
    Product = "Orders",
    Contact = "orders@example.com",
    BaseAddress = new Uri("https://api.example.com/v1/"),
});
```

`HttpPriceSource` takes an `HttpClient` in its constructor. If the contact differs by deployment, read it from the
service's own settings.

## Requests and retries

Every request sends a `User-Agent` such as `Orders/1.4.0 (orders@example.com)`, so that the source's owner can reach
you. A failure of the source, such as a 503, is retried with increasing delays. A 4xx response, such as a 429, is not,
and neither is a request that changes something. `SourceClientOptions` sets the retries, delays, and timeouts.

A request can take 2 minutes in total, with its retries and with reading the body. One that takes longer throws
`HttpRequestException`, as any other failed request does, so one `catch` covers both. `OperationCanceledException` means that you
canceled the request.

## Large responses

A response may hold 32 MB. Reading past that throws `HttpRequestException`, so a source cannot fill the service's memory
or disk. For a source that sends large files, set a higher `MaxResponseBytes`, and a longer `Timeout`, which a body that
you stream counts toward too:

```csharp
new SourceClientOptions
{
    Product = "Orders",
    Contact = "orders@example.com",
    MaxResponseBytes = 500 * 1024 * 1024,
    Timeout = TimeSpan.FromMinutes(30),
}
```

## Private addresses

The client connects only to public addresses, so a redirect or a link read from a source cannot reach another service on
your network. For a source on a private network, or a test that serves one on this machine, set
`AllowsPrivateAddresses`.

## Caches and rate limits

`AddSourceClient` returns the client's builder. A handler added to it runs for each attempt, so a rate limit counts
retries too.

```csharp
builder.Services.AddTransient<PriceRateLimitHandler>();
builder.Services.AddSourceClient<IPriceSource, HttpPriceSource>(options)
    .AddHttpMessageHandler<PriceRateLimitHandler>();
```

## Tests

To answer a client with responses kept in the repository, use `RecordedResponses` in
`Meadowlark.Foundation.Platform.Testing`.
