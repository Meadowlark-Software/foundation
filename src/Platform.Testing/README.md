# Meadowlark.Foundation.Platform.Testing

In-memory doubles of the `Meadowlark.Foundation.Platform` seams, for tests.

- `InMemoryFileSystem` behaves like `PhysicalFileSystem`, exceptions included, and takes its last-write times from an
  injected `TimeProvider`. Paths are case-sensitive unless `InMemoryFileSystemOptions.IgnoreCase` is set.
- `InMemoryEnvironment` reports the variables and directories given in `InMemoryEnvironmentOptions`.

Both pass the same contract tests as the physical implementations.
