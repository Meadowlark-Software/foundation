# Meadowlark.Foundation.Build

Shared build settings for Meadowlark .NET repositories. Referencing the package turns on:

- warnings as errors, nullable reference types and the latest C# version;
- in a packable project, an XML documentation file, so a public member without docs fails the build;
- the `Recommended` .NET analysis mode, with the naming, cancellation, logging and culture analyzers as errors, and
  without the rules that guard public arguments against null (CA1062), demand `LoggerMessage` delegates (CA1848 and
  CA1873, which only suggest) or avoid Visual Basic keywords in names (CA1716);
- C# code style and naming rules, enforced in the build, including a namespace that matches the file's folder
  (IDE0130), constants in PascalCase and Meadowlark's own analyzer for abbreviations;
- Meadowlark's own design rules: classes are sealed, null is left to the compiler, types and methods stay small,
  code cites no rule, and a long positional record is built with named arguments; and, outside test code, implementations are named for their
  mechanism, dependencies live in fields, and nothing static can change;
- a banned API list that rejects ambient time, environment, console, processes and unseeded randomness, and outside
  test code files, in favor of an injected `TimeProvider`, `IEnvironment`, `Random` and `IFileSystem`;
- in a package that names its last released version, a pack that fails on a breaking change the version does not
  allow.

A project that is not a package (`IsPackable` is `false`) or is a test project writes no documentation file, so its
public members need no XML docs: in application code, names and design carry the meaning. A service repository sets
`IsPackable` to `false` in its root `Directory.Build.props`. Most test frameworks set `IsTestProject`; xUnit v3 does
not, so the package sets it for any project that references `xunit.v3`. A project that sets `IsTestProject` to `false`
itself keeps that value.

EF Core migrations, the files named for their timestamp such as `20261204151321_CreateOrders.cs`, are treated as
generated code, so the analyzers pass over what `dotnet ef` writes.

## Use

Reference the package from the repository's root `Directory.Build.props`, so every project references it directly:

```xml
<ItemGroup>
  <PackageReference Include="Meadowlark.Foundation.Build" PrivateAssets="all" />
</ItemGroup>
```

The package's settings load after `Directory.Build.props`, so a repository cannot weaken them there.

## Counting failures

A repository being converted to these rules can first count what fails, by rule. `-p:TreatWarningsAsErrors=false`
is not enough: the package sets its rules' severities to error, and an error in one project stops every project that
references it from building, so most failures never show. `MeadowlarkCountOnly` reports the package's errors as
warnings instead, so every project builds:

```bash
dotnet build --no-incremental -tl:off -p:MeadowlarkCountOnly=true 2>&1 \
  | grep -E ': warning [A-Z]+[0-9]+:' | sort -u \
  | grep -oE 'warning [A-Z]+[0-9]+' | sort | uniq -c | sort -rn
```

The build prints each warning twice, which `sort -u` drops. The next build without the property compiles again, and
fails as before.

## Abbreviations

`MF0001` reports a name declared in source that writes an abbreviation of two or more letters in capitals, and says how
to write it as a word: `IoException`, `ParseUrl`, `MaxUtf8Length`. A one-letter word is not an abbreviation, so
`CreatingADirectory` and `AP2Factory` pass, and the `I` of an interface is a prefix. Overrides and interface
implementations take their names from elsewhere and are not reported. Rider reports these names too, so the IDE and the
build agree.

## Sealed classes

`MF0002` reports a class or record class that is neither `sealed`, `abstract` nor `static`, so inheritance is a
decision rather than a default. CA1852 already does this for internal types the assembly never derives from; this
covers public types too. xUnit's generated entry point, and the class the compiler makes for top-level statements,
are skipped.

## Null guards

`MF0003` reports `ArgumentNullException.ThrowIfNull` and `?? throw new ArgumentNullException`, which check at run time
what nullable reference types catch at compile time, and a null-forgiving `!` with no comment on its line, the line
above it or the line above its expression saying why the value cannot be null. Other guards, such as
`ArgumentOutOfRangeException.ThrowIfNegative`, stay. Tests and libraries only tests use need no comment on a `!`,
since the line before it usually sets up or asserts the value; they still drop null guards.

## Size limits

`MF0004` reports a type over 800 lines or 20 methods, a class or struct whose constructor takes more than 6
parameters, and a method or constructor over 150 lines, in tests too. Each part of a partial type is measured on its
own, and records are exempt from the constructor limit, since their parameters are data, not dependencies. A test, a
method with xUnit's `[Fact]` or an attribute derived from it such as `[Theory]`, does not count toward the 20 methods:
one test per behavior makes a long class that still reads clearly, and the line limit still bounds it. Past a
limit, split by responsibility; never build a dependency with `new` or make it optional to stay under.

## Citations

`MF0005` reports a comment or string literal that cites a rule by its number: a shared rule by its ID, such as
`csharp 16`, or a project rule, such as `AGENTS.md rule 8`, `AGENTS.md, rule 8`, `rule 8 (AGENTS.md)` or `rule 8 of
AGENTS.md`. A mention of a rule file without a rule number is not reported. Rules are renumbered and documents move, so
code says what it needs to in its own words. A test that cites rules on purpose disables `MF0005` with a comment saying
why.

`MF0010` reports a comment that cites a plan or a decision record by its file or folder: `docs/plan-deletion.md`,
`decision-serving-the-client.md`, `docs/decisions/2026-12-05-batch-releases.md` or `plans/`. Plans finish and records
move, so the comment says the fact it points at. It reads comments only, since a string holding such a path is usually
one the code reads, and other files under `docs/`, such as operations guides, are not reported. A repository with many
such comments can turn `MF0010` off while it rewrites them, and keep `MF0005`.

## Positional records

`MF0006` reports a call that builds a positional record of more than three parameters with an argument passed by
position. Past three, arguments read by position are easily swapped; name every one, as in
`new Line(Name: name, Price: price, Count: count, League: league)`, or give the record `required` or `init` properties.
The declaration itself is not reported. A record read from JSON is safe from a missing field only when the serializer
requires constructor parameters, as `Meadowlark.Foundation.Web` sets for request bodies.

Its code fix names each argument passed by position after the parameter at its position. Several arguments of an
expanded `params` parameter become one collection expression, `D: [4, 5]`; for a `params` array where that would bind
another constructor, or before C# 12, they become an array creation, `D: new int[] { 4, 5 }`. A name can change which
constructor a call binds, so the fix binds each named call again and leaves it by position, still reported, unless it
builds the record with the same constructor and compiles. To name every reported call in a repository at once, use "Fix all in solution" in the IDE,
or run:

```bash
dotnet format analyzers --diagnostics MF0006
```

## Test code

`MF0007`, `MF0008` and `MF0009` skip tests, which may use static helpers and `new` freely. Test code may also use
`File`, `Directory` and the other file APIs in `BannedSymbols.Files.txt`, such as to read a fixture kept in the
repository; the rest of `BannedSymbols.txt` still applies to it. A project is test code when
`IsTestProject` is `true` (see above), or when it is a library only tests use and says so in its project file:

```xml
<PropertyGroup>
  <IsTestSupportProject>true</IsTestSupportProject>
</PropertyGroup>
```

## Implementation names

`MF0007` reports a class named for being an implementation: one ending in `Impl` or `Implementation`, or a
`DefaultPriceSource` that implements `IPriceSource`. Name it for how it works instead: `HttpPriceSource`,
`CachedPriceSource`. A `Default` class with no such interface, such as `DefaultBuilderBody`, may name a concept of the
domain and is not reported, and neither are records, which are data rather than implementations.

## Primary constructors

`MF0008` reports a class that uses a primary constructor parameter anywhere but in the arguments to its base class. Such
a parameter can be reassigned and is not a field, so it hides state; take dependencies through an ordinary constructor
into `private readonly` fields. Records, and classes that only pass their parameters to a base, keep primary
constructors.

## Static state

`MF0009` reports a static field that is neither `const` nor `readonly`, and a static property with a setter. A static
member is a pure function, a registration extension method or a `readonly` lookup table, so nothing one caller does is
seen by another.

## Breaking changes

A package project that sets `PackageValidationBaselineVersion` to the version it was last released at is compared with
that version, restored from the package feed, each time it is packed. A breaking change to its public API, such as a
removed member or a changed signature, fails the pack unless the version was raised for it: the minor version before
1.0 (`0.3.x` to `0.4.0`), the major after (`1.4.x` to `2.0.0`). Set the property after each release:

```xml
<PropertyGroup>
  <Version>0.4.0</Version>
  <PackageValidationBaselineVersion>0.3.0</PackageValidationBaselineVersion>
</PropertyGroup>
```

The check covers the public API only, not behavior.

A package packed at the very version it was last released at, with `Version` equal to `PackageValidationBaselineVersion`,
must be the package that was released, since a feed keeps the first package pushed under a version. The pack fails if
its dependencies or framework references differ from the release's, or a file outside `lib/`, `ref/` and `runtimes/`
other than an assembly or symbol file does, such as one in `build/` or `content/`; the error lists both sides. A
dependency on another package of the same repository whose version was raised is the usual cause: raise this package's
version too. Assemblies are not compared, since a build elsewhere never reproduces them byte for byte.
