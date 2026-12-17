# Meadowlark.Foundation.Architecture

Checks that a codebase follows its architecture rules, for use in tests with any test framework.

Each check implements `IArchitectureCheck` and returns a `CheckResult` listing what it inspected and every violation.
A check that inspects nothing fails, so a rename cannot make it pass silently. With xUnit v3,
`Meadowlark.Foundation.Architecture.Xunit` adds `ArchitectureAssert.PassesAsync`.

```csharp
var result = await new SolutionCheck(new PhysicalFileSystem(), repositoryRoot, "Concerts.slnx", exceptions: [])
    .RunAsync(cancellationToken);
```

Checks that read the repository do so through `IFileSystem` from `Meadowlark.Foundation.Platform`, so they can be
tested against an `InMemoryFileSystem`. Rules a single file can show, such as sealed classes or null guards, are
analyzers in `Meadowlark.Foundation.Build` instead.

## Checks

| Check | Rule |
| --- | --- |
| `DependencyTableCheck` | Project references follow the dependency table in `AGENTS.md`. |
| `SolutionCheck` | Every project is in the `.slnx` solution, and every project it lists exists. |
| `PackageFreeCheck` | The named projects, such as `Shared`, reference no package or framework. |
| `MigrationCheck` | The migration job migrates the context of every project whose name ends `.Persistence`, and no other. |
| `RegistrationCheck` | A library's registration method registers each behavior type by type, not with a lambda, and registers no singleton or scoped type by type for two services. |

`MigrationCheck` takes the contexts the job migrates, such as `MigratedContexts()` from
`Meadowlark.Foundation.Persistence.Postgres`. The test project must reference every persistence project so that their
assemblies load.

`RegistrationCheck` also accepts a `Forward` from `Meadowlark.Foundation.Platform`, a typed client from
`AddHttpClient`, a delegate registered with a lambda, a type that a registered factory returns, and a type that a
given composer constructs.

## Known exceptions

Each check except `PackageFreeCheck` takes a list of known exceptions. An exception that no longer breaks the rule is
reported, so the list can only shrink.

## Dependency table

A row of the dependency table names one or more projects, or many through a pattern. `*` matches any characters,
including dots. A part that is exactly `X` is a slice: the one part a row such as `X.Services` matches. In a row's
second cell, `X` is any slice until the words "its own", and the row's own slice after them. Every project must match a
row, including test projects and tools:

| Project | May reference |
| --- | --- |
| `Shared` | none |
| `X` (contracts) | `Shared` |
| `X.Services` | any slice's `X`, `Shared` |
| `X.Persistence` | its own `X` and `X.Services`, `Persistence`, `Shared` |
| `Orders.Persistence` | also `Invoices.Services` |
| `*.Host` | `Registration*` |
| `Registration*` | `*` |
| `*Test*` | `*` |
| `*` | none |

A project uses the row that names it exactly, or else the first row, in table order, whose pattern matches it. An exact
row whose second cell starts with "also", like `Orders.Persistence`, adds to its pattern row's references. `X` alone
matches only names that another `X` row makes a slice.

Only backticked project names count in the second cell, so a cell that names no project must say "none" or "no
project". The check reports:

- a slice row, such as `X.Services`, that names a project it covers, since every slice could then reference it; give
  that exception its own row. A wildcard row, such as `*`, may name a project it covers.
- a pattern that matches no project, and an exact row for a project that does not exist.
