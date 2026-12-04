# Meadowlark.Foundation.Platform

Injectable seams for the file system and the process environment, so code never calls `File`, `Directory` or
`Environment` directly and tests can swap in the in-memory doubles from `Meadowlark.Foundation.Platform.Testing`.

- `IFileSystem`, implemented by `PhysicalFileSystem`. It throws the same exceptions as `System.IO` for the same
  failures, reads and writes UTF-8 without a byte order mark, and returns listings sorted, as full paths.
- `IEnvironment`, implemented by `ProcessEnvironment`: environment variables, the current and temporary directories,
  and special folders.

- `fileSystem.FindAncestorContaining(start, fileName)`: the nearest directory at or above `start` holding a file of that
  name, such as a test finding the repository root from `AppContext.BaseDirectory` and the solution file.

Register both with `services.AddPlatformServices()`.
