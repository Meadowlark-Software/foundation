# Finding what exists

Before writing one of these in a service, use the package's own. Each package's `README.md`, linked from
[`README.md`](../README.md), shows how.

## In a service

| When you would write | Use |
| --- | --- |
| A record bound from configuration, with its own checks | `AddSettings` and `ICheckedSettings` in Hosting |
| The same in an app published with native AOT | `PlainSettings` in Hosting |
| A `BackgroundService` with a timer | `AddScheduledJob` and `IScheduledJob` in Jobs |
| A filter or processor that keeps a secret in a path out of logs and traces | `SecretPaths` in ServiceDefaults' `ServiceDefaultSettings` |
| A process that does one thing and exits, such as an import | `AddRunOnceJob` and `IRunOnceJob` in Jobs |
| A lock so that one of several processes runs a job | `AddPostgresJobLock` in Persistence.Postgres |
| A status page for background work | `IJobBoard` in Jobs, which an endpoint of the app returns |
| A process that applies migrations, or a script of `GRANT`s | `AddPostgresMigrationJob` in Persistence.Postgres |
| A retry of a transaction that lost a race | `ISerializableWork` or `ICollisionRetry` in Persistence.Postgres |
| A message sent once its transaction commits | `AddOutbox` in Persistence.Postgres |
| Lists read a page at a time | `ToPageAsync` in Persistence.Postgres, `OkOrBadCursor` in Web, and `pagedLoadable` in the Angular package |
| An `HttpClient` for another company's API | `AddSourceClient` in Http |
| Middleware for headers, proxies, rate limits, or errors | `AddWebDefaults` and `UseWebDefaults` in Web |
| An error answer with a code or field errors | `Problems` in Web, and `serverErrorsOf` in the Angular package |
| Sign-in and sessions | `AddOpenIdSignIn` in Web.SignIn, and `AddPostgresSessions` in Persistence.Postgres |
| A check of who may sign in, or their roles | `AddPersonCheck` and `AddPersonRoles` in Web |
| Reading a JSON file that a person writes | `FormatPolicy` and `FileProblems` in FileFormats |
| Reading the disk, the environment, or the console | `IFileSystem`, `IEnvironment`, and `IConsole` in Platform |

## In an app host

| When you would write | Use |
| --- | --- |
| A Postgres container, its migration job, and their order | `AddServiceDatabase` |
| A Docker Compose environment for a server that several sites share | `AddComposeSite` |
| A reverse proxy with a certificate | `AddComposeSite`, which uses the server's shared proxy, and `AddSharedCaddyProxy`, which adds that proxy |
| A limit on a container's memory | `WithComposeMemoryLimit`, for Docker Compose |
| A `${NAME:-default}` in the Compose file | `WithComposeSetting` |
| A script that packs images for a server | The step `pack-<site>`, which `AddComposeSite` adds |
| A workflow that deploys to a server | The action in `actions/deploy-site/` |
| A Dockerfile that builds the client | `WithClient` |

## In a test

| When you would write | Use |
| --- | --- |
| A database for one test | `TestDatabase` in Persistence.Postgres.Testing |
| A run of the migration job, or a check of its role's rights | `MigratedDatabase` in Persistence.Postgres.Testing |
| A web host with a signed-in caller | `ApiSite` in Web.Testing |
| A service's whole pipeline on a real port | `LoopbackSite` in Web.Testing |
| A comparison of the committed OpenAPI document | `KeptOpenApiDocument` in Web.Testing |
| A service's host with its published settings | `ProjectHost` in AppHost.Testing |
| The Compose file that an app host publishes, and its services | `PublishedComposeFile` in AppHost.Testing |
| A fake file system, environment, or console | `InMemoryFileSystem`, `InMemoryEnvironment`, and `InMemoryConsole` in Platform.Testing |
| A fake `HttpMessageHandler` | `RecordedResponses` in Platform.Testing |
| A search of the committed files for secrets | `CommittedSecretsCheck` in Architecture |
| A walk up from the test's folder to the repository | `RepositoryRoot` in Platform.Testing |

## In a test of an Angular client

| When you would write | Use |
| --- | --- |
| A signed-in user, or a session endpoint that answers 401 | `provideFakeSession` in the Angular package's testing entry point |
| A spy on a full page load, such as one to a sign-in provider | `provideFakeNavigation` in the same |
| A clock that a test sets | `provideFakeClock` in the same |
| An error answer as the API sends it | `flushProblem` and `flushInvalid` in the same |
| A check of a page with axe | `assertAccessible` in the same |

`FindingTests` checks that each name here exists. When you add something that a service would otherwise write itself,
add a row.
