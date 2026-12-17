# Meadowlark.Foundation.FileFormats

Reads versioned JSON files that a person writes, such as a price list, a rule set, or a calibration, and reports every
problem at once. It has no dependencies, so any project can use it.

`System.Text.Json` ignores an unknown member, so a misspelled one silently keeps its default. A `FileFormat` rejects the
file instead and lists every problem:

```csharp
public static IFileFormat<RateTable> Rates { get; } = new FileFormat<RatesFile, RateTable>(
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

## Shape

The members of the file type, `RatesFile` above, define the shape: a `required` member, or a constructor parameter with
no default, must be present, and only a nullable member can be `null`. Names are camelCase, enums are written by name,
and comments and trailing commas are allowed. `FileWord.Of(value)` returns an enum value as a file writes it, for an
error message.

## Rules

`rules` runs once the shape is valid and adds what the type cannot express to the `FileProblems` it is given, with
`Add`, `AddUnless`, and `Distinct`.

## Versions

A file states its version as `major.minor`. `FormatPolicy` says which major versions this build reads, and a file with
any other major version is rejected before its members are checked. `FormatPolicy.For("rate table", "2.0", "1")` also
reads 1.x files. For a file not read through `FileFormat`, such as a log written line by line, call
`FormatPolicy.EnsureSupported` directly.

A service's settings, which environment variables can override, are read with `AddSettings` in
`Meadowlark.Foundation.Hosting` instead.
