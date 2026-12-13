# Meadowlark.Foundation.Platform

Injectable seams for the file system, the process environment and the console, so code never calls `File`,
`Directory`, `Environment` or `Console` directly and tests can swap in the in-memory doubles from `Meadowlark.Foundation.Platform.Testing`.

- `IFileSystem`, implemented by `PhysicalFileSystem`: `Files` reads, writes, moves and deletes files, and `Directories`
  creates, deletes, lists and ascends directories.
- `IEnvironment`, implemented by `ProcessEnvironment`: environment variables, the current and temporary directories,
  special folders, and the process's ID, processor count and bitness.
- `IConsole`, implemented by `ProcessConsole`: standard output, error and input, and whether each is redirected to a
  file or a pipe, for what a command-line tool says to whoever runs it, such as its usage. A redirected output or
  error is written as UTF-8 and flushed on every write, where .NET would use the console's code page. Diagnostics go
  to `ILogger`.

- `fileSystem.FindAncestorContaining(start, fileName)`: the nearest directory at or above `start` holding a file of that
  name, such as a test finding the repository root from `AppContext.BaseDirectory` and the solution file.

Register all three with `services.AddPlatformServices()`. Inject `IFileSystem` itself: its two halves are not registered
on their own.

```csharp
foreach (var path in _fileSystem.Directories.EnumerateFiles(folder, "*.json"))
{
    var text = await _fileSystem.Files.ReadTextAsync(path, cancellationToken);
}
```

The file system throws the exceptions `System.IO` does for the same failures, and reads and writes UTF-8 without a byte
order mark. It differs from `File` and `Directory` where their defaults surprise:

- Listings are sorted, return full paths and match patterns the same way on every platform. They include hidden entries,
  so a recursive listing of a repository goes into `.git`. A missing directory throws, so ask `Directories.Exists` first
  where one is expected.
- `Files.Delete` does nothing when the file's directory is missing, as when the file is.
- `Files.LastWriteUtc` of a missing file throws, instead of returning a date in 1601.
- `Files.OpenRead` opens a file that another process is writing, and a file from `Files.OpenWrite` can be read while it is
  written.

The synchronous reads and writes, such as `Files.ReadText`, are for code that is synchronous itself, such as a parser run
inside a script engine. Prefer the asynchronous ones wherever the caller can wait.

`JsonDefaults.Options` reads and writes JSON as `Meadowlark.Foundation.Web` does request and response bodies: the web
defaults, a positional record refused when its JSON leaves out a constructor parameter, numbers only from numbers, and
enums by name. Read a data file the repository keeps with it, so the file follows the API's rules;
`JsonDefaults.Apply(options)` sets the same on options of your own, and takes a `JsonNamingPolicy` for the enums' names.

`ConfigFormat` reads a configuration file a person writes. .NET's configuration binder ignores a member it does not know,
so a misspelled setting keeps its default without a word; `ConfigFormat` refuses the file, and lists everything wrong with
it at once:

```csharp
public static IConfigFormat<RateTable> Rates { get; } = new ConfigFormat<RatesFile, RateTable>(
    FormatPolicy.For("rate table", "1.0"),
    versionMember: "ratesVersion",
    build: (file, source) => new RateTable(file.Rates),
    rules: (file, problems) => problems.Distinct(file.Rates.Select(rate => rate.Currency), "rates", "currency"));

var rates = Rates.Parse(await fileSystem.Files.ReadTextAsync(path, cancellationToken), path);
```

```text
'rates.json' cannot be used as a rate table:
  - rates[0].curency is not a member here; the members are currency, perDollar
  - rates[0].currency is missing
  - rates[2].perDollar is "two", and it takes a number
```

The members of `RatesFile` say what the file holds: a `required` member, or a constructor parameter with no default, must
be there, and only a nullable one may be null. Names are camelCase, enums are written by name, and comments and trailing
commas are allowed. Use it for a file with a shape of its own, not for settings that environment variables override.

To let one instance serve two interfaces, register it by its own type and forward each interface to it:

```csharp
services.AddSingleton<ProductionCatalog>()
    .Forward<IItemPrices, ProductionCatalog>()
    .Forward<IOpenOrders, ProductionCatalog>();
```

A forward takes the lifetime of the implementation's registration, so register that first. Registering
`ProductionCatalog` again for each interface would make one instance per interface. Forward to the class registered by
its own type, not to another interface it implements: `Forward<IItemPrices, IProductionInputs>()` compiles only if
`IProductionInputs` derives from `IItemPrices`, and a class serving two unrelated interfaces is forwarded twice, as
above. The registration check in `Meadowlark.Foundation.Architecture` accepts a forward, where it rejects a factory
lambda doing the same.
