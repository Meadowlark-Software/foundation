# Meadowlark.Foundation.Platform.Testing

In-memory doubles of the `Meadowlark.Foundation.Platform` seams, for tests.

- `InMemoryFileSystem` behaves like `PhysicalFileSystem`, exceptions included, and takes its last-write times from an
  injected `TimeProvider`. What a stream from `Files.OpenWrite` holds is stored when it is flushed or disposed. Paths are case-sensitive unless `InMemoryFileSystemOptions.IgnoreCase` is set.
- `InMemoryEnvironment` reports the variables, directories and process facts given in `InMemoryEnvironmentOptions`. It is
  a 64-bit process with one processor unless the options say otherwise.
- `RepositoryRoot.Path` is the repository a test runs from, the nearest folder above the test's binaries holding
  `Directory.Packages.props`, and `RepositoryRoot.Combine("data", "seed.json")` a path below it, for a test that reads
  a file kept in the repository. `RepositoryRoot.Containing(fileName)` looks for another marker, such as a solution
  file in a subfolder.
- `InMemoryConsole` reads the input it is given and keeps what is written, in `Written` and `ErrorWritten`, and both in
  the order they were written, as a terminal would show them, in `Transcript`. Set `IsOutputRedirected`,
  `IsErrorRedirected` or `IsInputRedirected` to test a tool that behaves differently in a pipe.

The file system and the environment pass the same contract tests as the physical implementations.
