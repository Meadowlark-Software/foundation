# Meadowlark.Foundation.Build

Shared build settings, analyzers, and banned APIs for Meadowlark .NET repositories.

Reference the package from the repository's root `Directory.Build.props`, so every project references it directly:

```xml
<ItemGroup>
  <PackageReference Include="Meadowlark.Foundation.Build" PrivateAssets="all" />
</ItemGroup>
```

The package's settings load after `Directory.Build.props`, so a repository cannot weaken them there.

## Settings

Referencing the package turns on:

- warnings as errors, nullable reference types, and the latest C# version;
- in a packable project, an XML documentation file, so a public member without docs fails the build;
- the `Recommended` .NET analysis mode, with the naming, cancellation, logging, and culture analyzers as errors, and
  without CA1062 (null guards on public arguments), CA1848 and CA1873 (`LoggerMessage` delegates), and CA1716 (Visual
  Basic keywords in names);
- C# code style and naming rules, enforced in the build, including IDE0130 (namespace matches folder), PascalCase
  constants, and `MF0001` for abbreviations;
- the Meadowlark design rules below;
- a banned API list that rejects ambient time, environment, console, processes, unseeded randomness, and, outside test
  code, files, in favor of an injected `TimeProvider`, `IEnvironment`, `Random`, and `IFileSystem`;
- in a package that names its last released version, a pack that fails on a breaking change the version does not
  allow.

A project that is not packable (`IsPackable` is `false`) or is a test project writes no documentation file, so its
public members need no XML docs. A service repository sets `IsPackable` to `false` in its root `Directory.Build.props`.
xUnit v3 does not set `IsTestProject`, so the package sets it for any project that references `xunit.v3`, unless the
project sets it to `false` itself.

EF Core migrations, files named for their timestamp such as `20261204151321_CreateOrders.cs`, are treated as generated
code, so the analyzers skip what `dotnet ef` writes.

## Counting failures

A repository being converted to these rules can count failures by rule first. An error in one project stops every
project that references it from building, so most failures never show; `MeadowlarkCountOnly` leaves the rules as
warnings, so every project builds:

```bash
dotnet build --no-incremental -tl:off -p:MeadowlarkCountOnly=true 2>&1 \
  | grep -E ': warning [A-Z]+[0-9]+:' | sort -u \
  | grep -oE 'warning [A-Z]+[0-9]+' | sort | uniq -c | sort -rn
```

The build prints each warning twice, which `sort -u` removes. The next build without the property recompiles and fails
as before.

## Abbreviations

`MF0001` reports a name declared in source that writes an abbreviation of two or more letters in capitals, and suggests
the word form: `IoException`, `ParseUrl`, `MaxUtf8Length`. A one-letter word is not an abbreviation, so
`CreatingADirectory` and `AP2Factory` pass, and an interface's `I` is a prefix. Overrides and interface implementations
are not reported. Rider reports the same names.

## Sealed classes

`MF0002` reports a class or record class that is not `sealed`, `abstract`, or `static`, so inheritance is a decision
rather than a default. Unlike CA1852, it covers public types. xUnit's generated entry point, the class for top-level
statements, and a class with a BenchmarkDotNet `[Benchmark]` method are skipped.

## Null guards

`MF0003` reports `ArgumentNullException.ThrowIfNull` and `?? throw new ArgumentNullException`, which nullable reference
types make redundant, and a null-forgiving `!` with no comment saying why the value cannot be null on its line, the line
above it, or the line above its expression. Other guards, such as `ArgumentOutOfRangeException.ThrowIfNegative`, are
allowed. Test code needs no comment on a `!`, but still drops null guards.

## Size limits

Four rules keep types and methods small, in tests too:

| Rule | Reports | Limit | `.editorconfig` key | Ceiling key |
| --- | --- | --- | --- | --- |
| `MF0011` | A type over the line limit | 800 | `meadowlark_max_type_lines` | `meadowlark_type_lines_ceiling` |
| `MF0012` | A type over the method limit | 20 | `meadowlark_max_methods` | `meadowlark_methods_ceiling` |
| `MF0013` | A class or struct constructor over the parameter limit | 6 | `meadowlark_max_constructor_parameters` | `meadowlark_constructor_parameters_ceiling` |
| `MF0014` | A method or constructor over the line limit | 150 | `meadowlark_max_method_lines` | `meadowlark_method_lines_ceiling` |

Each rule has its own severity and suppression. Change a limit for the files an `.editorconfig` section covers; a value
that is not a positive whole number is ignored:

```ini
[test/**.cs]
meadowlark_max_type_lines = 1200
```

For a type that is over a limit and cannot be split yet, record the debt as a ceiling in a section for its file alone.
The code can grow to the ceiling and no further, and `MF0015` reports a ceiling above the file's largest value, saying
what to lower it to, or to remove it once the code is within the limit. Prefer a ceiling to suppressing a size rule,
which lets the type keep growing:

```ini
[src/Engine/Planner.cs]
meadowlark_type_lines_ceiling = 950
```

Each part of a partial type is measured on its own. Records are exempt from the constructor limit, because their
parameters are data. Methods with xUnit's `[Fact]`, or an attribute derived from it such as `[Theory]`, do not count
toward the method limit. Past a limit, split by responsibility; never construct a dependency with `new` or make it
optional to stay under.

## Citations

`MF0005` reports a comment or string literal that cites a rule by number: a shared rule by its ID, such as `csharp 16`,
or a project rule, such as `AGENTS.md rule 8`, `AGENTS.md, rule 8`, `rule 8 (AGENTS.md)`, or `rule 8 of AGENTS.md`. A
rule file mentioned without a rule number is not reported. Rules are renumbered, so code says what it needs in its own
words. A test that cites rules on purpose disables `MF0005` with a comment saying why.

`MF0010` reports a comment that cites a plan or decision record by its file or folder: `docs/plan-deletion.md`,
`decision-serving-the-client.md`, `docs/decisions/2026-12-05-batch-releases.md`, or `plans/`. It reads comments only,
since a string with such a path is usually one the code reads, and other files under `docs/`, such as operations
guides, are not reported. A repository with many such comments can turn `MF0010` off while it rewrites them.

To report other citation forms, such as a decision's number or a section of a spec, add a regular expression:
`meadowlark_rule_citation_pattern` for `MF0005` (comments and strings) or `meadowlark_document_citation_pattern` for
`MF0010` (comments only). Each adds to the built-in forms, and an invalid regular expression is ignored. An
`.editorconfig` value ends at `#` or `;`, so write those as `\x23` and `\x3B`:

```ini
[*.cs]
meadowlark_document_citation_pattern = \bD\d{2,}\b|§\d+(?:\.\d+)*|\bM\d+\b
```

## Positional records

`MF0006` reports a call that creates a positional record with more than three parameters and passes an argument by
position, because such arguments are easily swapped. Name every argument, as in
`new Line(Name: name, Price: price, Count: count, League: league)`, or give the record `required` or `init`
properties. The declaration is not reported. A record read from JSON is protected from a missing field only when the
serializer requires constructor parameters, as `Meadowlark.Foundation.Web` sets for request bodies.

The code fix names each positional argument. Several arguments of an expanded `params` parameter become one collection
expression, `D: [4, 5]`, or an array creation, `D: new int[] { 4, 5 }`, where a collection expression would bind
another constructor or before C# 12. If naming would change which constructor a call binds, or stop it compiling, the
fix leaves that call as it is, still reported. A call that was on one line and would exceed the file's
`max_line_length` (120 if unset) is wrapped one argument per line. To fix every call at once, use "Fix all in solution"
in the IDE, or run:

```bash
dotnet format analyzers --diagnostics MF0006
```

## Test code

`MF0007`, `MF0008`, and `MF0009` skip test code, which can use static helpers and `new` freely. Test code can also use
`File`, `Directory`, and the other file APIs in `BannedSymbols.Files.txt`, such as to read a fixture; the rest of
`BannedSymbols.txt` still applies. A project is test code when `IsTestProject` is `true`, or when it is a library only
tests use and says so:

```xml
<PropertyGroup>
  <IsTestSupportProject>true</IsTestSupportProject>
</PropertyGroup>
```

## Implementation names

`MF0007` reports a class named for being an implementation: one ending in `Impl` or `Implementation`, or a
`DefaultPriceSource` that implements `IPriceSource`. Name it for how it works instead, such as `HttpPriceSource` or
`CachedPriceSource`. A `Default` class with no such interface, such as `DefaultBuilderBody`, and records are not
reported.

## Primary constructors

`MF0008` reports a class that uses a primary constructor parameter anywhere except in its base class arguments. Such a
parameter is mutable and is not a field, so it hides state; take dependencies through an ordinary constructor into
`private readonly` fields. Records, and classes that only pass their parameters to a base, can keep primary
constructors.

The code fix converts the class to an ordinary constructor:

- **Fields.** A parameter the members use becomes a `private readonly` field named `_camelCase`, not `readonly` if
  something assigns the parameter. A field already initialized with the parameter, such as
  `private readonly IClock _source = clock;`, is reused.
- **Initializers.** An initializer that reads a parameter moves into the constructor, so it now runs after the base
  class's constructor.
- **Base arguments.** Arguments to the base become the constructor's `: base(...)`.
- **Partial classes.** Every part is rewritten.
- **Docs.** The class's `<param>` docs move to the constructor.
- **Inferred names.** A tuple element or anonymous type member named by the parameter gets an explicit name, and
  `nameof` the parameter becomes a string.

A class that already has a member with a new field's name is left for a person to convert. To convert every class at
once, run:

```bash
dotnet format analyzers --diagnostics MF0008
```

## Static state

`MF0009` reports a static field that is neither `const` nor `readonly`, and a static property with a setter, so nothing
one caller does is seen by another.

## Breaking changes

A package project that sets `PackageValidationBaselineVersion` to its last released version is compared with that
version, restored from the package feed, each time it is packed. A breaking change to its public API, such as a removed
member or changed signature, fails the pack unless the version was raised for it: the minor version before 1.0 (`0.3.x`
to `0.4.0`), the major version after (`1.4.x` to `2.0.0`). Set the property after each release, for every package at
once where they share one version:

```xml
<PropertyGroup>
  <Version>0.4.0</Version>
  <PackageValidationBaselineVersion>0.3.0</PackageValidationBaselineVersion>
</PropertyGroup>
```

The check covers the public API only, not behavior.
