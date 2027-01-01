# Dependencies

Which project may reference which.

| Project | May reference |
| --- | --- |
| `Actors` | No project and no package |
| `Actors.Generators` | No project; the `Microsoft.CodeAnalysis.CSharp` package |
| `Actors.Groceries` | `Actors.Web`, `Web.SignIn`, and `Actors.Generators` as an analyzer; the ASP.NET Core framework |
| `Actors.Groceries.AppHost` | `AppHost`; the `Aspire.Hosting`, `Aspire.Hosting.Docker`, and `Aspire.Hosting.Dotnet` packages. It names `Actors.Groceries` by its path only |
| `Actors.Nats` | `Actors`; the `NATS.Net` package |
| `Actors.Sample` | `Actors.Nats`, and `Actors.Generators` as an analyzer |
| `Actors.Shop` | `Actors.Nats`, and `Actors.Generators` as an analyzer |
| `Actors.Testing` | `Actors` |
| `Actors.Web` | `Actors.Nats`, `Hosting`, for the settings, `Platform`, for the computer's name, and `Actors.Generators` as an analyzer; the ASP.NET Core framework |
| `AppHost` | No project; the `Aspire.Hosting`, `Aspire.Hosting.Docker`, `Aspire.Hosting.Dotnet`, `Aspire.Hosting.JavaScript` and `Aspire.Hosting.PostgreSQL` packages, and `YamlDotNet`, a security pin |
| `AppHost.Azure` | `AppHost`; the `Aspire.Hosting.Azure.AppContainers`, `Aspire.Hosting.Azure.KeyVault`, and `Aspire.Hosting.Azure.PostgreSQL` packages |
| `AppHost.Testing` | No project; the `Aspire.Hosting` and `Aspire.Hosting.Testing` packages, and `YamlDotNet`, a security pin |
| `Architecture` | `Platform` |
| `Build` | `Build.Analyzers` and `Build.CodeFixes`, packed as analyzers; the `Microsoft.CodeAnalysis.BannedApiAnalyzers` package, passed on to consumers |
| `Build.Analyzers` | No project; the `Microsoft.CodeAnalysis.CSharp` package |
| `Build.CodeFixes` | `Build.Analyzers`, for its rules' IDs; the `Microsoft.CodeAnalysis.CSharp.Workspaces` package |
| `Commands` | `Platform`, for `IConsole`; the `Microsoft.Extensions.DependencyInjection` and `System.CommandLine` packages |
| `DataProtection` | No project; the ASP.NET Core framework |
| `DataProtection.Azure` | `DataProtection`; the ASP.NET Core framework; the `Azure.Extensions.AspNetCore.DataProtection.Keys` and `Azure.Identity` packages |
| `FileFormats` | No project and no package |
| `Hosting` | No project; the `Microsoft.Extensions.Configuration.Binder` package, for `AddSettings`, and `Microsoft.Extensions.Configuration.Json`, for `AddLocalSettings` |
| `Http` | No project; the `Microsoft.Extensions.Http.Resilience` package, for the retries |
| `Jobs` | `Hosting`, whose `ApiDocumentBuild` says when no job runs |
| `Persistence.Postgres` | `DataProtection`, `Hosting`, `Jobs`, `Platform`, for the pages it reads; the ASP.NET Core framework; the `Npgsql.EntityFrameworkCore.PostgreSQL` and `EFCore.NamingConventions` packages |
| `Persistence.Postgres.Testing` | `Persistence.Postgres`, whose contexts a test database is for and whose serializable work it hands out; the ASP.NET Core framework; the `Npgsql`, `Testcontainers.PostgreSql`, and `xunit.v3.extensibility.core` packages |
| `Platform` | No project and no package |
| `Platform.Testing` | `Platform` |
| `Processes` | No project and no package |
| `Processes.Windows` | `Platform`, for `IEnvironment`, `Processes` |
| `ServiceDefaults` | `Hosting`, whose settings check the health port's; the ASP.NET Core framework, `Microsoft.Extensions.ServiceDiscovery` and the `OpenTelemetry` exporter, hosting and instrumentation packages |
| `Web` | `Hosting`, `Jobs`, for the job board it maps, `Platform`, for the JSON settings it applies to bodies and the pages it answers with; the ASP.NET Core framework and the `Microsoft.AspNetCore.OpenApi` package |
| `Web.SignIn` | `Web`; the ASP.NET Core framework and the `Microsoft.AspNetCore.Authentication.OpenIdConnect` package |
| `Web.Testing` | `Web`; the ASP.NET Core framework and the `Microsoft.Extensions.Diagnostics.Testing` package |
| `Templates` | No project and no package; the projects under `content/` belong to the repositories it creates, not to this one |
| `Actors.Tests` | `Actors`, and `Actors.Generators` as an analyzer; the `Microsoft.Extensions.TimeProvider.Testing` package |
| `Actors.Generators.Tests` | `Actors`, whose types the snippets use, `Actors.Generators`; the `Microsoft.CodeAnalysis.CSharp` package |
| `Actors.Nats.Tests` | `Actors.Nats`, and `Actors.Generators` as an analyzer; the `Testcontainers.Nats` package |
| `Actors.Groceries.Tests` | `Actors.Groceries`, `Actors.Testing`, `Web.Testing`; the `Microsoft.Extensions.TimeProvider.Testing` package |
| `Actors.Shop.Tests` | `Actors.Shop`, `Actors.Testing`; the `Microsoft.Extensions.TimeProvider.Testing` package |
| `Actors.Web.Tests` | `Actors.Web`, `Actors.Testing`, `Web.Testing`, and `Actors.Generators` as an analyzer; the `Microsoft.Extensions.TimeProvider.Testing` and `Testcontainers.Nats` packages |
| `Actors.Testing.Tests` | `Actors.Testing`, and `Actors.Generators` as an analyzer; the `Microsoft.Extensions.TimeProvider.Testing` package |
| `AppHost.Tests` | `AppHost`, `AppHost.Tests.Shared`, `Architecture`, for the registration check of a method it alone can call, `Platform`, `ServiceDefaults`, which says where the probes must ask; the `Aspire.Hosting.Azure.AppContainers` package, for a real Container Apps environment, and `Aspire.Hosting.Docker`, for a real Compose environment |
| `AppHost.Testing.Tests` | `AppHost.Testing`, `AppHost.Azure`, whose ingress helper the hosts it builds are published with, `AppHost.Tests.Shared`; `Hosting`, `ServiceDefaults`, and `Web`, whose settings checks the hosts it builds run |
| `AppHost.Azure.Tests` | `AppHost.Azure`, `AppHost.Tests.Shared`, for the same model and publish step as `AppHost.Tests`, `Architecture`, for the registration check of a method it alone can call, `Platform`; the `Microsoft.Extensions.TimeProvider.Testing` package |
| `Architecture.Tests` | `Architecture`, `DataProtection`, `Jobs`, `Persistence.Postgres`, `Platform.Testing`, `Tests.Shared`, `Web`; the ASP.NET Core framework |
| `Build.Analyzers.Tests` | `Build.Analyzers`, `Build.CodeFixes`; the `Microsoft.CodeAnalysis.CSharp` and `Microsoft.CodeAnalysis.CSharp.Workspaces` packages |
| `Build.Tests` | No project; it embeds `src/Build/build/*` instead, and `src/Platform/PublicAPI.*.txt`, to check the members that messages name |
| `Commands.Tests` | `Commands`, `Platform.Testing` |
| `DataProtection.Azure.Tests` | `DataProtection.Azure` |
| `DataProtection.Tests` | `DataProtection`; the `Microsoft.Extensions.TimeProvider.Testing` package |
| `FileFormats.Tests` | `FileFormats` |
| `Hosting.Tests` | `Hosting`; the ASP.NET Core framework |
| `Http.Tests` | `Http`, `Platform.Testing`, for the network it answers with; the `Microsoft.Extensions.TimeProvider.Testing` package |
| `Jobs.Tests` | `Jobs`; the ASP.NET Core framework |
| `Persistence.Postgres.Tests` | `Persistence.Postgres`, `Persistence.Postgres.Testing`, `Web`, `Web.Testing`; the ASP.NET Core framework |
| `Platform.Tests` | `Platform`, `Platform.Testing` |
| `Processes.Tests` | `Processes` |
| `Processes.Windows.Tests` | `Architecture`, for the registration check, which `Architecture.Tests` cannot run on a Windows assembly, `Platform`, `Processes`, `Processes.Windows`; the `Microsoft.Extensions.DependencyInjection` package |
| `Processes.Benchmarks` | `Processes`; the `BenchmarkDotNet` package |
| `ServiceDefaults.Tests` | `ServiceDefaults` |
| `Packages.Tests` | `Platform`, `Tests.Shared` |
| `Templates.Tests` | `Platform`, `Tests.Shared` |
| `Web.SignIn.Native` | `Web.SignIn`, `Web.Testing`, for its cookie handler; the ASP.NET Core framework |
| `Web.SignIn.Tests` | `Web.SignIn`, `Web.Testing` |
| `Web.Tests` | `Web`, `Web.Testing`; the `Microsoft.AspNetCore.OpenApi` package, for the build files that `AddOpenApi` needs |
| `Tests.Shared` | `Platform`, `Platform.Testing`, for the repository's root; the `xunit.v3.extensibility.core` package, for the test's cancellation token |
| `AppHost.Tests.Shared` | `AppHost`, `Tests.Shared`; the `xunit.v3.assert` package |

`RepositoryArchitectureTests` enforces this table. The table does not list `Build.Analyzers`, which every project runs
as an analyzer through `Directory.Build.props`, as consumers run it from the Build package.

The table does not cover the npm packages, whose dependencies are:

| npm package | Depends on |
| --- | --- |
| `@meadowlark-software/typescript-config` | Nothing; the tools it configures are peer dependencies |
| `@meadowlark-software/angular-config` | `@meadowlark-software/typescript-config`; the tools it configures are peer dependencies |
| `@meadowlark-software/angular` | Angular, RxJS, and `tslib`, with `axe-core` as an optional peer dependency for its `testing` entry point |
| `@meadowlark-software/schematics` | `@angular-devkit/core` and `@angular-devkit/schematics` |
