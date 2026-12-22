# Meadowlark.Foundation.Platform

Injectable abstractions over the file system, environment and console, so tests can replace them with the in-memory
doubles in `Meadowlark.Foundation.Platform.Testing`.

```csharp
services.AddPlatformServices();
```

## File system

`IFileSystem` groups file operations in `Files` and directory operations in `Directories`, and `PhysicalFileSystem`
implements it with the `System.IO` exceptions. Listings are sorted and include hidden entries, and text is UTF-8
without a byte order mark. `FindAncestorContaining` finds the nearest directory that holds a marker file.

```csharp
foreach (var path in fileSystem.Directories.EnumerateFiles(folder, "*.json"))
{
    var text = await fileSystem.Files.ReadTextAsync(path, cancellationToken);
}
```

## Environment and console

`IEnvironment` gives the environment variables, well-known directories and process properties, and `ProcessEnvironment`
implements it. `IConsole` is for what a command-line tool tells its user, and `ProcessConsole` writes it as UTF-8.

```csharp
var home = environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
await console.Out.WriteLineAsync($"Using {home}");
```

## JSON

`JsonDefaults.Options` are the serializer options `Meadowlark.Foundation.Web` uses for request and response bodies.
Read data files with them so the files follow the API's rules, or call `JsonDefaults.Apply` on your own options.

```csharp
var order = JsonSerializer.Deserialize<Order>(text, JsonDefaults.Options);
```

## Paging

`PageRequest` asks for a page of a list and `Page` holds its rows and the cursor to the next, so a service can page
without knowing where the rows are kept. `ToPageAsync` in `Meadowlark.Foundation.Persistence.Postgres` reads a page, and
`OkOrBadCursor` in `Meadowlark.Foundation.Web` answers with one.

```csharp
Task<Page<Order>?> ListAsync(string customer, PageRequest page, CancellationToken cancellationToken);
```

## Forwarding

`Forward` lets one instance serve two service types: register it by its own type, then forward each service type to it.

```csharp
services.AddSingleton<ProductionCatalog>()
    .Forward<IItemPrices, ProductionCatalog>()
    .Forward<IOpenOrders, ProductionCatalog>();
```
