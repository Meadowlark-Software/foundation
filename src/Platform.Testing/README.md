# Meadowlark.Foundation.Platform.Testing

In-memory test doubles for the `Meadowlark.Foundation.Platform` abstractions. The file system and the environment pass
the same contract tests as the physical implementations.

## File system

`InMemoryFileSystem` behaves like `PhysicalFileSystem`, including its exceptions, and takes last-write times from a
`TimeProvider`:

```csharp
var fileSystem = new InMemoryFileSystem(new FakeTimeProvider());
```

Content written to a stream from `Files.OpenWrite` is stored when the stream is flushed or disposed. Paths are
case-sensitive unless `InMemoryFileSystemOptions.IgnoreCase` is set.

## Environment

`InMemoryEnvironment` reports the variables, directories, and process values in `InMemoryEnvironmentOptions`. By
default it is a 64-bit process with one processor.

## Console

`InMemoryConsole` reads the input it is given and records output in `Written`, errors in `ErrorWritten`, and both, in
the order they were written, in `Transcript`. Set `IsOutputRedirected`, `IsErrorRedirected`, or `IsInputRedirected` to
test a tool that behaves differently in a pipe.

## Repository root

`RepositoryRoot.Path` is the nearest directory above the test's binaries that contains `Directory.Packages.props`, for
a test that reads a file kept in the repository. `RepositoryRoot.Combine("data", "seed.json")` returns a path below it,
and `RepositoryRoot.Containing(fileName)` finds a directory by another marker, such as a solution file in a subfolder.
