# Meadowlark.Foundation.FileFormats

Reads versioned JSON files that a person writes, such as a price list, a rule set or a calibration. It references
nothing, so any project can use it.

`FileFormat` describes one kind of file. `System.Text.Json` ignores a member it does not know, so a misspelled one keeps
its default without a word; `FileFormat` refuses the file, and lists everything wrong with it at once:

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

- **What the file holds.** The members of `RatesFile` say: a `required` member, or a constructor parameter with no
  default, must be there, and only a nullable one may be null. Names are camelCase, enums are written by name, and
  comments and trailing commas are allowed. `FileWord.Of(value)` is an enum's value as a file writes it, for a message
  that names one.
- **Rules of its own.** `rules` runs once the shape is right, and adds what the shape cannot say to the `FileProblems`
  it is given, with `Add`, `AddUnless` and `Distinct`.
- **Its version.** A file states its version as `major.minor`. `FormatPolicy` says which majors this build reads, and
  the file is refused before its members are judged when its major is not one of them:
  `FormatPolicy.For("rate table", "2.0", "1")` still reads 1.x. Use `FormatPolicy` by itself, with `EnsureSupported`,
  for a file that is not read through `FileFormat`, such as a log written line by line.

A service's settings, which environment variables may override, are read with `AddSettings` in
`Meadowlark.Foundation.Hosting` instead.
