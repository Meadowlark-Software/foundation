# Meadowlark.Foundation.FileFormats

Reads versioned JSON files that a person writes, such as a price list, a rule set, or a calibration, and reports every
problem at once. It has no dependencies, so any project can use it.

```csharp
public static IFileFormat<RateTable> Rates { get; } = new FileFormat<RatesFile, RateTable>(
    FormatPolicy.For("rate table", "1.0"),
    versionMember: "ratesVersion",
    build: (file, source) => new RateTable(file.Rates));

switch (Rates.Parse(await fileSystem.Files.ReadTextAsync(path, cancellationToken), path))
{
    case FileReading<RateTable>.Read(var rates):
        return rates;
    case FileReading<RateTable>.Refused(var message):
        console.Error.WriteLine(message);
        break;
}
```

When a mistake in the file is a bug, such as in one the application ships, `Rates.Parse(text, path).OrThrow()` returns
the value or throws an `InvalidDataException` with the same message.

## Shape

The members of the file type, `RatesFile` above, define what the file must contain. Unlike `System.Text.Json`, which
ignores an unknown member, `FileFormat` refuses the file with a message that lists every problem.

```text
'rates.json' cannot be used as a rate table:
  - rates[0].curency is not a known member; the members are currency, perDollar
  - rates[0].currency is missing
  - rates[2].perDollar is "two", but must be a number
```

## Rules

The `rules` action checks what the type cannot express and adds each problem to a `FileProblems`. In a message, use
`FileWord.Of` to write an enum value as the file does.

```csharp
rules: (file, problems) => problems.Distinct(file.Rates.Select(rate => rate.Currency), "rates", "currency")
```

## Versions

A file states its version as `major.minor`, and `FormatPolicy` says which major versions this build reads. Call
`FormatPolicy.EnsureSupported` directly for a file not read through `FileFormat`, such as a log written line by line.

```csharp
FormatPolicy.For("rate table", "2.0", "1"); // Also reads 1.x files.
```

To read a service's settings, which environment variables can override, use `AddSettings` in
`Meadowlark.Foundation.Hosting` instead.
