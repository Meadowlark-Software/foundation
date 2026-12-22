# Meadowlark.Foundation.Build

Shared build settings, analyzers, and banned APIs for Meadowlark .NET repositories.

```xml
<!-- Directory.Build.props at the repository root -->
<ItemGroup>
  <PackageReference Include="Meadowlark.Foundation.Build" PrivateAssets="all" />
</ItemGroup>
```

## Settings

The package's settings load after `Directory.Build.props`, so a repository cannot weaken them there. They turn on:

- Warnings as errors, nullable reference types, and the latest C# version.
- The `Recommended` analysis mode, with stricter naming, cancellation, logging, and culture rules.
- Code style in the build, and the Meadowlark rules below.
- A banned API list that rejects direct use of the clock, environment, console, processes, unseeded randomness, and,
  outside test code, files. Inject a `TimeProvider`, `IEnvironment`, `IConsole`, `Random`, or `IFileSystem` instead.

A packable project writes an XML documentation file, so a public member without docs fails the build. The analyzers
treat EF Core migrations as generated code.

Some rules skip test code, which is a project that sets `IsTestProject` or `IsTestSupportProject`. The package sets
`IsTestProject` for xUnit v3. Set `IsTestSupportProject` in a library that only tests use:

```xml
<PropertyGroup>
  <IsTestSupportProject>true</IsTestSupportProject>
</PropertyGroup>
```

## Counting failures

When you convert a repository to these rules, set `MeadowlarkCountOnly` to report them as warnings, so that every
project builds and you can count the failures by rule:

```bash
dotnet build --no-incremental -tl:off -p:MeadowlarkCountOnly=true 2>&1 \
  | grep -E ': warning [A-Z]+[0-9]+:' | sort -u \
  | grep -oE 'warning [A-Z]+[0-9]+' | sort | uniq -c | sort -rn
```

## Breaking changes

Set `PackageValidationBaselineVersion` to a package's last released version. Packing then fails on a breaking change to
its public API unless you raise the version for it: the minor version before 1.0, or the major version after.

```xml
<PropertyGroup>
  <Version>0.4.0</Version>
  <PackageValidationBaselineVersion>0.3.0</PackageValidationBaselineVersion>
</PropertyGroup>
```

## Rules

Each rule's description, shown in the IDE, says what it reports and what it skips.

### Abbreviations

`MF0001` reports an abbreviation in capitals. Write it as a word: `IoException`, not `IOException`.

### Sealed classes

`MF0002` reports a class that is not `sealed`, `abstract`, or `static`, including a public one.

### Null guards

`MF0003` reports `ArgumentNullException.ThrowIfNull`, `?? throw new ArgumentNullException`, and a `!` with no comment
that says why the value cannot be null.

```csharp
var order = orders.Find(id)!; // Validate checked that the order exists.
```

### Size limits

`MF0011` to `MF0014` limit a type's lines and methods, a constructor's parameters, and a method's lines, in tests too.
To change a limit for some files, set it in an `.editorconfig` section. To accept one file that is over a limit, set a
ceiling for it; `MF0015` reports the ceiling when the code no longer needs it.

```ini
[src/Engine/Planner.cs]
meadowlark_type_lines_ceiling = 950
```

### Citations

`MF0005` reports a comment or string that cites a rule by number, such as `AGENTS.md rule 8`. `MF0010` reports a comment
that cites a plan or decision record by its file. State the reason itself instead.

### Positional records

`MF0006` reports a positional argument to a record with more than three parameters. Its code fix names them.

```csharp
new Line(Name: name, Price: price, Count: count, League: league);
```

### Implementation names

`MF0007` reports a class whose name says only that it is an implementation, such as `PriceSourceImpl` or a
`DefaultPriceSource` that implements `IPriceSource`. Name it for how it works, such as `HttpPriceSource`.

### Primary constructors

`MF0008` reports a class that uses a primary constructor parameter as state. Its code fix moves the parameters into
`private readonly` fields that a regular constructor sets.

```bash
dotnet format analyzers --diagnostics MF0008
```

### Static state

`MF0009` reports a static field that is neither `const` nor `readonly`, and a static property with a setter.
