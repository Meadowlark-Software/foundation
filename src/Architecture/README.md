# Meadowlark.Foundation.Architecture

Checks that a codebase follows its architecture rules, for use in tests with any test framework. Each check returns a
`CheckResult` listing what it inspected and every violation, so a check that silently inspects nothing (after a rename,
say) fails instead of passing.

| Check | Rule |
| --- | --- |
| `DependencyTableCheck` | Project references follow the dependency table in `AGENTS.md` |
| `SolutionCheck` | Every project is in the `.slnx` solution, and every project it lists exists |
| `PackageFreeCheck` | The named projects, such as `Shared`, reference no package or framework |
| `MigrationCheck` | The migration job migrates the context of every project whose name ends `.Persistence`, and no other, given the contexts it migrates, such as `MigratedContexts()` from `Meadowlark.Foundation.Persistence.Postgres`; the test project references every persistence project, so their assemblies load |
| `RegistrationCheck` | A library's registration method registers each behavior type, by type, not with a lambda; a `Forward` from `Meadowlark.Foundation.Platform` and a typed client from `AddHttpClient` count as by type, a delegate may be registered with a lambda, a type a registered factory's public method or a delegate returns needs no registration, and neither does one that a type named as a composer constructs; and no singleton or scoped type is registered by type for two services, which would make two instances |

## Dependency table patterns

A row of the dependency table names one or more projects, or many through a pattern, so a repository with many slices
keeps its table short. `*` matches any run of characters, dots included. A part that is exactly `X` is a slice: the one
part a row such as `X.Services` matches. In a row's second cell, `X` is any slice, until the words "its own", after
which it is the row's own slice. Every project must match a row, test projects and tools included, so a table usually
ends with rows for them:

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

A project takes the row naming it exactly, or else the first row, in the table's order, whose pattern matches it, so
an exact row can widen or narrow one project's references. An exact row whose second cell starts with "also", like
`Orders.Persistence` above, keeps its pattern row's references and adds its own. `X` alone matches only names some other
`X` row makes a slice, never every one-part project.

Only backticked names of projects count in the second cell; words such as "anything" allow nothing, so a cell that
names no project must say "none" or "no project". A slice row, such as `X.Services`, that names a project it covers is
reported, since every slice's project could then reference it: give that exception its own row. A wildcard row, such as
`*` for the rest, may name a project it covers, such as `Shared`. A pattern that matches no project is
reported, as an exact row for a project that does not exist is.

These need a whole repository or a running container. Rules a single file can show, such as sealed classes, null
guards, size limits and rule citations, are analyzers in `Meadowlark.Foundation.Build` instead, so they are reported
while typing and fail the build.

Each check but `PackageFreeCheck`, whose list of projects is itself the choice, takes a list of known exceptions. An exception that no longer breaks the rule is itself reported, so the list
only shrinks.

Checks that read the repository do so through `IFileSystem` from `Meadowlark.Foundation.Platform`, so they can be
tested against an `InMemoryFileSystem`. With xUnit v3, `Meadowlark.Foundation.Architecture.Xunit` adds `ArchitectureAssert.PassesAsync`.
