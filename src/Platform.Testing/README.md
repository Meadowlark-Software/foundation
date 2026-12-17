# Meadowlark.Foundation.Platform.Testing

In-memory test doubles for the `Meadowlark.Foundation.Platform` abstractions. The file system and the environment pass
the same contract tests as the physical implementations.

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

`InMemoryEnvironment` reports the variables, directories and process values in `InMemoryEnvironmentOptions`.

## Console

`InMemoryConsole` reads the input it is given and records output in `Written`, errors in `ErrorWritten`, and both, in
the order they were written, in `Transcript`. Its `IsOutputRedirected` and related properties test a tool that behaves
differently in a pipe.

```csharp
Assert.Equal("Hello, Ada" + Environment.NewLine, console.Written);
```

## Repository root

`RepositoryRoot.Path` is the repository that holds the test's binaries, for a test that reads a file kept in it.
`RepositoryRoot.Combine` returns a path below it, and `RepositoryRoot.Containing` finds a directory by another marker.

```csharp
var seed = await File.ReadAllTextAsync(RepositoryRoot.Combine("data", "seed.json"), cancellationToken);
```
