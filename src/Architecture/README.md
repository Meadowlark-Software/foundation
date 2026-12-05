# Meadowlark.Foundation.Architecture

Checks that a codebase follows its architecture rules, for use in tests with any test framework. Each check returns a
`CheckResult` listing what it inspected and every violation, so a check that silently inspects nothing (after a rename,
say) fails instead of passing.

| Check | Rule |
| --- | --- |
| `DependencyTableCheck` | Project references follow the dependency table in `AGENTS.md` |
| `SolutionCheck` | Every project is in the `.slnx` solution, and every project it lists exists |
| `PackageFreeCheck` | The named projects, such as `Shared`, reference no package or framework |
| `RegistrationCheck` | A library's registration method registers each behavior type, by type, not with a lambda; a `Forward` from `Meadowlark.Foundation.Platform` counts as by type |

## Dependency table patterns

A row of the dependency table names one project, or many through a pattern, so a repository with many slices keeps
its table short. `*` matches any run of characters, dots included. A part that is exactly `X` is a slice: the one part a
row such as `X.Services` matches. In a row's second cell, `X` is any slice, until the words "its own", after which it is
the row's own slice:

| Project | May reference |
| --- | --- |
| `X` (contracts) | `Shared` |
| `X.Services` | any slice's `X`, `Shared` |
| `X.Persistence` | its own `X` and `X.Services`, `Persistence`, `Shared` |
| `*.Host` | `Registration*` |
| `Registration*` | `*` |

A project takes the row naming it exactly, or else the first row, in the table's order, whose pattern matches it, so
an exact row can widen or narrow one project's references. `X` alone matches only names some other `X` row makes a
slice, never every one-part project. A pattern that matches no project is reported, as an exact row for a project that
does not exist is.

These need a whole repository or a running container. Rules a single file can show, such as sealed classes, null
guards, size limits and rule citations, are analyzers in `Meadowlark.Foundation.Build` instead, so they are reported
while typing and fail the build.

Each check but `PackageFreeCheck`, whose list of projects is itself the choice, takes a list of known exceptions. An exception that no longer breaks the rule is itself reported, so the list
only shrinks.

Checks that read the repository do so through `IFileSystem` from `Meadowlark.Foundation.Platform`, so they can be
tested against an `InMemoryFileSystem`. With xUnit v3, `Meadowlark.Foundation.Architecture.Xunit` adds `ArchitectureAssert.PassesAsync`.
