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

These need a whole repository or a running container. Rules a single file can show, such as sealed classes, null
guards, size limits and rule citations, are analyzers in `Meadowlark.Foundation.Build` instead, so they are reported
while typing and fail the build.

Each check but `PackageFreeCheck`, whose list of projects is itself the choice, takes a list of known exceptions. An exception that no longer breaks the rule is itself reported, so the list
only shrinks.

Checks that read the repository do so through `IFileSystem` from `Meadowlark.Foundation.Platform`, so they can be
tested against an `InMemoryFileSystem`. With xUnit v3, `Meadowlark.Foundation.Architecture.Xunit` adds `ArchitectureAssert.PassesAsync`.
