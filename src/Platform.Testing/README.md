# Meadowlark.Foundation.Platform.Testing

In-memory test doubles for the `Meadowlark.Foundation.Platform` abstractions, and recorded responses for HTTP clients.

```csharp
var fileSystem = new InMemoryFileSystem(new FakeTimeProvider());
var environment = new InMemoryEnvironment(new InMemoryEnvironmentOptions
{
    Variables = new Dictionary<string, string> { ["TZ"] = "UTC" },
});
using var console = new InMemoryConsole(input: "yes\n");
```

## File system

`InMemoryFileSystem` behaves like `PhysicalFileSystem`, including its exceptions, and takes last-write times from a
`TimeProvider`. `InMemoryFileSystemOptions` sets the current directory and whether paths ignore case.

## Environment

`InMemoryEnvironment` reports the variables, directories, and process values in `InMemoryEnvironmentOptions`.

## Console

`InMemoryConsole` reads the input you give it. It records output in `Written`, errors in `ErrorWritten`, and both, in
the order they were written, in `Transcript`. To test a tool that behaves differently in a pipe, set
`IsOutputRedirected` and its related properties.

```csharp
Assert.Equal("Hello, Ada" + Environment.NewLine, console.Written);
```

## Recorded responses

`RecordedResponses` is an `HttpMessageHandler` that answers each address with the responses you give it, in order, and
records the requests in `Requests`.

```csharp
using var network = new RecordedResponses()
    .Answer("https://api.example.com/prices", HttpStatusCode.ServiceUnavailable)
    .Answer("https://api.example.com/prices", pricesJson);
var prices = new HttpPriceSource(new HttpClient(network) { BaseAddress = new Uri("https://api.example.com/") });
```

To test a registered client with its retries, make it the client's primary handler:

```csharp
services.AddSourceClient<IPriceSource, HttpPriceSource>(options).ConfigurePrimaryHttpMessageHandler(() => network);
```

## Repository root

`RepositoryRoot.Path` is the root of the repository that contains the test's binaries. `RepositoryRoot.Combine` returns
a path below it, and `RepositoryRoot.Containing` finds a directory by another marker file.

```csharp
var seed = await File.ReadAllTextAsync(RepositoryRoot.Combine("data", "seed.json"), cancellationToken);
```
