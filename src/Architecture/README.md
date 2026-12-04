# Meadowlark.Foundation.Architecture

Checks that a codebase follows its architecture rules, for use in tests with any test framework. Each check returns a
`CheckResult` listing what it inspected and every violation, so a check that silently inspects nothing (after a rename,
say) fails instead of passing.

| Check | Rule |
| --- | --- |
| `DependencyTableCheck` | Project references follow the dependency table in `AGENTS.md` |
| `SolutionCheck` | Every project is in the `.slnx` solution, and every project it lists exists |
| `PackageFreeCheck` | The named projects, such as `Shared`, reference no package or framework |
| `RegistrationCheck` | A library's registration method registers each behavior type, by type, not with a lambda |
| `SealedCheck` | Classes that are neither abstract nor static are sealed |
| `TypeShapeCheck` | Types and methods stay within line, method and constructor-parameter limits |
| `NullGuardCheck` | No `ThrowIfNull` or `?? throw new ArgumentNullException`, and every `!` has a comment |
| `CitationCheck` | Comments and string literals cite no rule, plan, decision or ticket |

Each check but `PackageFreeCheck`, whose list of projects is itself the choice, takes a list of known exceptions. An exception that no longer breaks the rule is itself reported, so the list
only shrinks.

Source checks read files through `IFileSystem` from `Meadowlark.Foundation.Platform`, so they can be tested against an
`InMemoryFileSystem`. With xUnit v3, `Meadowlark.Foundation.Architecture.Xunit` adds `ArchitectureAssert.PassesAsync`.
