# Meadowlark.Foundation.Architecture

Checks that a codebase follows its architecture rules, for use in tests with any test framework.

```csharp
var result = await new SolutionCheck(new PhysicalFileSystem(), repositoryRoot, "Concerts.slnx", exceptions: [])
    .RunAsync(cancellationToken);
Assert.True(result.Passed, string.Join(Environment.NewLine, result.Violations));
```

Each check implements `IArchitectureCheck` and returns a `CheckResult`, which passes only if the check inspected
something and found no `Violation`. With xUnit v3, `ArchitectureAssert.PassesAsync` in
`Meadowlark.Foundation.Architecture.Xunit` runs a check and lists its violations. For rules that a single file can
break, use the analyzers in `Meadowlark.Foundation.Build`.

## Checks

| Check | Rule |
| --- | --- |
| `SolutionCheck` | Every project is in the `.slnx` solution, and every project it lists exists. |
| `DependencyTableCheck` | Project references follow a dependency table in a Markdown file. |
| `PackageFreeCheck` | The named projects, such as `Shared`, reference no package or framework. |
| `MigrationCheck` | The migration job migrates the context of every persistence project, and no other. |
| `RegistrationCheck` | A library's registration method registers each behavior type by type, not with a lambda. |

Pass the known violations as `exceptions`; a check reports each one that no longer breaks the rule.

```csharp
new RegistrationCheck(
    typeof(IPriceSource).Assembly.GetTypes(), services => services.AddPricingServices(), exceptions: []);
new MigrationCheck(fileSystem, repositoryRoot, "Meadowlark.Orders.", migrationHost.Services.MigratedContexts());
```

## Dependency table

`DependencyTableCheck` reads a table under a `Dependencies` heading. Each row names projects and the projects they may
reference. A name can contain the wildcard `*` and the slice placeholder `X`; the XML docs give the matching rules.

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
