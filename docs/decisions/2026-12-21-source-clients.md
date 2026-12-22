# A third-party source's client comes from a package

**Question.** Factor, Finch and Quartermaster each set up their own clients for the sites they read. Each builds its own
`User-Agent`, and two use the resilience library's standard handler, which retries 408 and 429, though the shared rules
say a 4xx is never retried. Where should the common part live, and how much of it is common?

**Choice.**

- `Meadowlark.Foundation.Http` has one method, `AddSourceClient`, for the `User-Agent`, the retries and the timeouts. It
  uses `Microsoft.Extensions.Http.Resilience`, which all three applications already do.
- Caching and rate limits stay with each application, as handlers on the builder it returns.
- `RecordedResponses`, which stands in for the network, is in `Platform.Testing`.

The alternatives were:

- to put it in `ServiceDefaults`, for every client: a client of our own service needs no contact, and may retry more;
- to use the standard handler with other settings: it also has a circuit breaker and a limit on concurrent requests,
  which a client that reads a source in the background does not need;
- to limit retries to a share of the requests, with the library's retry budget: an import would then fail or pass by how
  many of its pages had failed before;
- to give the recorded responses a package of their own: one more to add, for one type that needs only .NET.

**Reason.** What the three share is how to be a polite caller, and it is what each got slightly wrong. What they do not
share, such as ESI's error limits, depends on the source.

A timed-out attempt throws `HttpRequestException`, not the library's own exception, so a caller that handles a source
that is down also handles one that is slow.

**Revisit** if two applications need the same cache or rate limit.
