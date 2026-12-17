# Meadowlark.Foundation.Architecture

Checks that a codebase follows its architecture rules, for use in tests with any test framework.

```csharp
var result = await new SolutionCheck(new PhysicalFileSystem(), repositoryRoot, "Concerts.slnx", exceptions: [])
    .RunAsync(cancellationToken);
Assert.True(result.Passed, string.Join(Environment.NewLine, result.Violations));
```

Each check implements `IArchitectureCheck` and returns a `CheckResult`, which passes only if the check inspected
something and found no `Violation`. With xUnit v3, `ArchitectureAssert.PassesAsync` in
`Meadowlark.Foundation.Architecture.Xunit` runs a check and lists its violations. Rules a single file can show are
analyzers in `Meadowlark.Foundation.Build` instead.

## Checks

| Check | Rule |
| --- | --- |
| `SolutionCheck` | Every project is in the `.slnx` solution, and every project it lists exists. |
| `DependencyTableCheck` | Project references follow a dependency table in a Markdown file. |
| `PackageFreeCheck` | The named projects, such as `Shared`, reference no package or framework. |
| `MigrationCheck` | The migration job migrates the context of every persistence project, and no other. |
| `RegistrationCheck` | A library's registration method registers each behavior type by type, not with a lambda. |

Checks that take `exceptions` report an exception that no longer breaks the rule, so the list can only shrink. Checks
that read the repository take an `IFileSystem`, so they can be tested against `InMemoryFileSystem` from
`Meadowlark.Foundation.Platform.Testing`.

```csharp
new RegistrationCheck(
    typeof(IPriceSource).Assembly.GetTypes(), services => services.AddPricingServices(), exceptions: []);
new MigrationCheck(fileSystem, repositoryRoot, "Meadowlark.Orders.", migrationHost.Services.MigratedContexts());
```

## Dependency table

`DependencyTableCheck` reads a table under a `Dependencies` heading. A row names projects, or many through `*` and the
slice placeholder `X`, and the projects they may reference; its XML docs give the matching rules.

| Project | May reference |
| --- | --- |
| `Shared` | none |
| `X` (contracts) | `Shared` |
| `X.Services` | any slice's `X`, `Shared` |
| `X.Persistence` | its own `X` and `X.Services`, `Shared` |
| `Orders.Persistence` | also `Invoices.Services` |
| `*Test*` | `*` |
| `*` | none |

```csharp
new DependencyTableCheck(fileSystem, repositoryRoot, "AGENTS.md", exceptions: []);
```
