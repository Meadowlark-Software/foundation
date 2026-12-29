# Meadowlark.Foundation.Architecture

Checks that a codebase follows its architecture rules, for use in tests with any test framework.

```csharp
[Fact]
public Task EveryProjectIsInTheSolution() => ArchitectureAssert.PassesAsync(
    new SolutionCheck(RepositoryRoot.Path, "Concerts.slnx"), TestContext.Current.CancellationToken);
```

`ArchitectureAssert.PassesAsync` throws an exception when the check inspected nothing or found any violation, and lists
every violation. To read the result yourself, call the check's `RunAsync`. `RepositoryRoot` is in
`Meadowlark.Foundation.Platform.Testing`. For rules that a single file can break, use the analyzers in
`Meadowlark.Foundation.Build`.

## Checks

| Check | Rule |
| --- | --- |
| `SolutionCheck` | Every project is in the `.slnx` solution, and every project it lists exists. |
| `DependencyTableCheck` | Project references follow a dependency table in a Markdown file. |
| `PackageFreeCheck` | The named projects, such as `Shared`, reference no package or framework. |
| `MigrationCheck` | The migration job migrates the context of every persistence project, and no other. |
| `RegistrationCheck` | A library's registration method registers each behavior type by type, not with a lambda. |
| `CommittedSecretsCheck` | No file git would commit holds what looks like a secret, such as a private key or an API key. |

Pass the known violations as `exceptions`; a check reports each one that no longer breaks the rule.

```csharp
new RegistrationCheck(
    typeof(IPriceSource).Assembly.GetTypes(), services => services.AddPricingServices(),
    exceptions: ["Meadowlark.Pricing.PriceImport"]);
new MigrationCheck(repositoryRoot, "Meadowlark.Orders.", migrationHost.Services.MigratedContexts());
```

## Secrets

`CommittedSecretsCheck` asks git which files it would commit, so git must be installed and the tests must run in a
repository. It names a secret's file, line, and kind, never its text. It finds only secrets with an unmistakable shape,
and none in the history, so it does not replace your host's secret scanning.

```csharp
new CommittedSecretsCheck(repositoryRoot, exceptions: ["test/Keys/unused.pem"]);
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
new DependencyTableCheck(repositoryRoot, "AGENTS.md");
```
