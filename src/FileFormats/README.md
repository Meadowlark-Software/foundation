# Meadowlark.Foundation.FileFormats

Reads versioned JSON files that a person writes, such as a price list, a rule set or a calibration, and reports every
problem at once. It has no dependencies, so any project can use it.

```csharp
public static IFileFormat<RateTable> Rates { get; } = new FileFormat<RatesFile, RateTable>(
    FormatPolicy.For("rate table", "1.0"),
    versionMember: "ratesVersion",
    build: (file, source) => new RateTable(file.Rates));

var rates = Rates.Parse(await fileSystem.Files.ReadTextAsync(path, cancellationToken), path);
```

## Shape

The members of the file type, `RatesFile` above, define what the file must contain. Unlike `System.Text.Json`, which
ignores an unknown member, `FileFormat` rejects the file with an `InvalidDataException` that lists every problem.

```text
'rates.json' cannot be used as a rate table:
  - rates[0].curency is not a member here; the members are currency, perDollar
  - rates[0].currency is missing
  - rates[2].perDollar is "two", and it takes a number
```

## Rules

The `rules` action adds what the type cannot express to a `FileProblems`, once the shape is valid. `FileWord.Of` gives
an enum value as the file writes it, for a message.

```csharp
rules: (file, problems) => problems.Distinct(file.Rates.Select(rate => rate.Currency), "rates", "currency")
```

## Versions

A file states its version as `major.minor`, and `FormatPolicy` says which major versions this build reads. Call
`FormatPolicy.EnsureSupported` directly for a file not read through `FileFormat`, such as a log written line by line.

```csharp
FormatPolicy.For("rate table", "2.0", "1"); // Also reads 1.x files.
```

A service's settings, which environment variables can override, are read with `AddSettings` in
`Meadowlark.Foundation.Hosting` instead.
