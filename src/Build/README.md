# Meadowlark.Foundation.Build

Shared build settings, analyzers and banned APIs for Meadowlark .NET repositories.

```xml
<!-- Directory.Build.props at the repository root -->
<ItemGroup>
  <PackageReference Include="Meadowlark.Foundation.Build" PrivateAssets="all" />
</ItemGroup>
```

## Settings

The package's settings load after `Directory.Build.props`, so a repository cannot weaken them there. They turn on
warnings as errors, nullable reference types, the latest C# version, the `Recommended` analysis mode with stricter
naming, cancellation, logging and culture rules, code style in the build, and the Meadowlark rules below. A banned API
list rejects ambient time, environment, console, processes, unseeded randomness and, outside test code, files, in favor
of an injected `TimeProvider`, `IEnvironment`, `Random` and `IFileSystem`.

A packable project writes an XML documentation file, so a public member without docs fails the build. EF Core
migrations are treated as generated code.

Some rules skip test code: a project with `IsTestProject`, which the package sets for xUnit v3, or a library only tests
use that says so:

```xml
<PropertyGroup>
  <IsTestSupportProject>true</IsTestSupportProject>
</PropertyGroup>
```

## Counting failures

`MeadowlarkCountOnly` leaves the rules as warnings, so a repository being converted can build every project and count
what fails by rule:

```bash
dotnet build --no-incremental -tl:off -p:MeadowlarkCountOnly=true 2>&1 \
  | grep -E ': warning [A-Z]+[0-9]+:' | sort -u \
  | grep -oE 'warning [A-Z]+[0-9]+' | sort | uniq -c | sort -rn
```

## Breaking changes

A package that names its last released version in `PackageValidationBaselineVersion` fails to pack on a breaking change
to its public API, unless the version was raised for it: the minor version before 1.0, the major after.

```xml
<PropertyGroup>
  <Version>0.4.0</Version>
  <PackageValidationBaselineVersion>0.3.0</PackageValidationBaselineVersion>
</PropertyGroup>
```

## Rules

Each rule's description, shown in the IDE, says what it reports and what it skips.

### Abbreviations

`MF0001` writes an abbreviation as a word: `IoException`, `ParseUrl`, not `IOException`, `ParseURL`.

### Sealed classes

`MF0002` reports a class that is not `sealed`, `abstract` or `static`, public ones included.

### Null guards

`MF0003` reports `ArgumentNullException.ThrowIfNull` and `?? throw new ArgumentNullException`, and a `!` with no
comment saying why the value cannot be null.

```csharp
var order = orders.Find(id)!; // Validate checked that the order exists.
```

### Size limits

`MF0011` to `MF0014` limit a type's lines and methods, a constructor's parameters and a method's lines, in tests too.
An `.editorconfig` section changes a limit for its files, or records a file's debt as a ceiling, which `MF0015` reports
once the code is smaller.

```ini
[src/Engine/Planner.cs]
meadowlark_type_lines_ceiling = 950
```

### Citations

`MF0005` reports a citation of a rule by number, such as `AGENTS.md rule 8`, and `MF0010` a comment that cites a plan
or decision record by its file. Code says what it needs in its own words.

### Positional records

`MF0006` reports a positional argument to a record with more than three parameters. Its code fix names them.

```csharp
new Line(Name: name, Price: price, Count: count, League: league);
```

### Implementation names

`MF0007` reports a class named for being an implementation, such as `PriceSourceImpl` or a `DefaultPriceSource` that
implements `IPriceSource`; name it for how it works, such as `HttpPriceSource`.

### Primary constructors

`MF0008` reports a class that uses a primary constructor parameter as state. Its code fix moves the parameters into
`private readonly` fields set by an ordinary constructor.

```bash
dotnet format analyzers --diagnostics MF0008
```

### Static state

`MF0009` reports a static field that is neither `const` nor `readonly`, and a static property with a setter.
