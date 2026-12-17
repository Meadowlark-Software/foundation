# Meadowlark.Foundation.Platform

Injectable abstractions over the file system, environment, and console, so tests can replace them with the in-memory
doubles in `Meadowlark.Foundation.Platform.Testing`.

| Interface | Implementation | Provides |
| --- | --- | --- |
| `IFileSystem` | `PhysicalFileSystem` | File operations in `Files`, directory operations in `Directories` |
| `IEnvironment` | `ProcessEnvironment` | Environment variables, well-known directories, and process properties |
| `IConsole` | `ProcessConsole` | Standard input, output, and error, for a command-line tool's own output |

Register all three with `services.AddPlatformServices()`, and inject `IFileSystem` rather than its `Files` or
`Directories`, which are not registered.

```csharp
foreach (var path in _fileSystem.Directories.EnumerateFiles(folder, "*.json"))
{
    var text = await _fileSystem.Files.ReadTextAsync(path, cancellationToken);
}
```

## File system

The file system throws the same exceptions as `System.IO`, and reads and writes UTF-8 without a byte order mark. It
differs from `File` and `Directory` in these ways:

- Listings are sorted, return full paths, match patterns the same way on every platform, and include hidden entries.
  Listing a missing directory throws.
- `Files.Delete` does nothing when the file's directory is missing.
- `Files.LastWriteUtc` throws for a missing file instead of returning a date in 1601.
- `Files.OpenRead` can open a file another process is writing, and a file opened with `Files.OpenWrite` can be read
  while it is written.

Prefer the asynchronous methods; use the synchronous ones, such as `Files.ReadText`, only from synchronous code.

`fileSystem.FindAncestorContaining(start, fileName)` returns the nearest directory at or above `start` that contains
`fileName`, such as a repository root found from `environment.BaseDirectory`.

## Console

`ProcessConsole` writes redirected output and error as UTF-8 and flushes on every write. Write diagnostics to
`ILogger`, not the console.

## JSON

`JsonDefaults.Options` are the serializer options `Meadowlark.Foundation.Web` uses for request and response bodies: the
web defaults, required constructor parameters, strict number handling, and enums as strings. Use them to read data files,
so the files follow the API's rules. `JsonDefaults.Apply(options, enumNaming)` applies the same settings to your own
options.

## Forwarding

To let one instance serve two service types, register it by its own type, then forward each service type to it:

```csharp
services.AddSingleton<ProductionCatalog>()
    .Forward<IItemPrices, ProductionCatalog>()
    .Forward<IOpenOrders, ProductionCatalog>();
```

A forward takes the lifetime of the implementation's registration, so register the implementation first. Forward to the
class registered by its own type, not to another interface it implements. The registration check in
`Meadowlark.Foundation.Architecture` accepts forwards.
