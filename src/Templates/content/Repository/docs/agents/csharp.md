<!-- Temporary copy of documents/agents/csharp.md (commit 2e90cac, 2026-12-12), until the sync script exists. Edit it there, not here. -->
# C# rules

Rules 5, 8, 10 to 12, 14's `!` comment and 16's file seam do not apply to tests or libraries only tests use
(`IsTestSupportProject`).

## Build

1. **Every project builds with `Meadowlark.Foundation.Build`, referenced from the root `Directory.Build.props`, and
   does not weaken its settings.**
   `.editorconfig` holds only formatting; analyzer severities live in the package. Lines run to 160 columns.
   **Enforced by.** The build.

2. **Package versions live only in `Directory.Packages.props`, and tools, if any, in `.config/dotnet-tools.json`.**
   **Enforced by.** Central package management.

3. **`LangVersion` is `latest`; use `preview` only for a named feature, set in the project file that uses it, with a
   comment saying which.**
   **Why.** The package sets `latest` after `Directory.Build.props`.

## Structure

4. **Project references follow the project's dependency table, in or linked from `AGENTS.md`.**
   Every project is in the solution, and a project the table gives no package references none.
   **Enforced by.** The dependency table, solution and package-free checks.

5. **Only a composition root builds a container or resolves from one; a library registers its types in an
   `Add<Project>Services` method in its own `DependencyInjection` folder.**
   Register types, not lambdas, except for a creation delegate; `AddHttpClient<T>` is by type. Per-type methods such as
   `AddScheduledJob<T>` may sit beside it. A library may build a host only for a server it runs apart from the
   application's pipeline, such as health probes. A CLI may build a container per command.
   **Enforced by.** The registration check, for the library's own registrations.

6. **One type per file, named after the type.**
   Exceptions: a contract file holding a request, its response and the small types only they use; one file of EF entity
   types per context; nested and `file`-local types.

6a. **A declared name writes an abbreviation of two or more letters as a word: `IoException`, `ParseUrl`.**
    **Enforced by.** `MF0001`.

## Types

7. **Classes are `sealed` by default and `internal` unless another project or a consuming repository uses them.**
   `abstract` and `static` types say why in a comment. Records are `sealed` or the `abstract` base of sealed cases.
   **Enforced by.** `MF0002`; CA1852.

8. **A type with behavior is an interface plus a sealed implementation named for its mechanism, even with one
   implementation.**
   `HttpPriceSource : IPriceSource`, never `PriceSourceImpl` or `DefaultPriceSource`. Data types get no interface.
   **Enforced by.** `MF0007`, for the name.

9. **Data is a `record` with `required` or `init` properties, updated with `with`.**
   Each request and result has its own record, with no shared base. Collections in contracts are `IReadOnlyList<T>` or
   `IReadOnlyDictionary<TKey, TValue>`. Past three parameters, a positional record is built with named arguments, and
   read from JSON only with `RespectRequiredConstructorParameters`.
   **Enforced by.** `MF0006`, for arguments.

9a. **Expose only what a consumer uses: members only the library or its tests use are `internal`, a value with a few
    valid shapes is built only through named factories, and a writer only the library uses is internal behind a
    read-only public interface.**
    **Enforced by.** `PublicAPI.*.txt` (PublicApiAnalyzers), in packages.

10. **A class with behavior takes its dependencies through its constructor into `private readonly _fields`.**
    Primary constructors are for records and for constructors that only pass arguments to a base.
    **Enforced by.** `MF0008`.

11. **A behavior instance comes from the container, or from a factory, creation delegate or composer whose one job is to
    make it, never from its user's `new`.**
    A composer makes parts that share state. What they make is not registered. Another type reads or computes the input.
    **Enforced by.** The registration check.

12. **A `static` member is a pure function, a registration extension method, or a `readonly` lookup table; no static
    holds mutable state.**
    A reader or parser of a format is never static. Registration running before any container may keep one process
    fact in a static, passed as a parameter. A method writing through a seam it is passed is impure, so it suppresses
    CA1822.
    **Enforced by.** `MF0009`, for mutable state.

13. **A type stays under 800 lines, 20 methods and 6 constructor dependencies, and a method under 150 lines.**
    Past a limit, split by responsibility. Never make a dependency optional to stay under.
    **Enforced by.** `MF0011` to `MF0015`.

## Nulls and failures

14. **Null is the compiler's to catch: no `ThrowIfNull` or `?? throw new ArgumentNullException`, and every `!` has a
    comment saying why the value cannot be null.**
    Other guards come first, using throw helpers such as `ArgumentOutOfRangeException.ThrowIfNegative`.
    **Enforced by.** `MF0003`.

15. **An expected failure is a case of the union, or of the closed record hierarchy, that the operation returns; never
    `null`, a tuple, an `out` pair or a `default` union.**
    Use a union for unrelated existing types and a `closed record` hierarchy for cases that share data. Switch without
    a discard arm, so a new case fails the build (CS8509).

## Environment

16. **Get time from `TimeProvider` (or Rx's `IScheduler`), files from `IFileSystem`, process facts from `IEnvironment`,
    the console from `IConsole`, and randomness from a `Random`, all injected.**
    Store instants as UTC `DateTimeOffset`; measure durations with `GetTimestamp` and `GetElapsedTime`. Tests advance
    time with `FakeTimeProvider` or `TestScheduler`, and fix or rewind it with a hand-written clock.
    **Enforced by.** `BannedSymbols.txt` (RS0030).

17. **Every async method that does I/O takes a `CancellationToken` and passes it on.**
    **Enforced by.** CA2016, for passing it on.

18. **Pass the culture and string comparison wherever the default depends on the machine.**
    **Enforced by.** CA1304, CA1305, CA1307, CA1309, CA1310 and CA1311 as errors.

## Configuration and logging

19. **Each module binds its configuration to its own options record, validated at startup; only the composition root
    reads configuration.**
    A registration method on `IHostApplicationBuilder` is part of the composition root and may bind its own section. A
    package may read its own fixed section from `IConfiguration` where a forgotten call fails silently.
    **Enforced by.** `ValidateOnStart`.

20. **Libraries log through `ILogger<T>` with message templates; where logs go is the composition root's decision.**
    **Enforced by.** CA2254.

## Documentation

21. **Only packages have XML docs: `<summary>` says what, `<remarks>` why the code is not obvious.**
    **Enforced by.** CS1591, in packable projects.

## Persistence

22. **Each area has one `DbContext` and one schema, with no foreign keys or navigation properties across contexts.**
    EF entity types stay in `.Persistence`, and repositories return contract types.

23. **Create migrations only with the repository's script, apply them only from the migration host, and never edit one
    that has been applied.**

24. **Every migration works with the code before it and the code after it.**
    Add first and remove in a later deploy: a new column is nullable or has a default, and a column is dropped only once
    no deployed code uses it.

## HTTP

25. **Endpoints are minimal APIs returning `TypedResults`, grouped per area; an endpoint only validates input, calls a
    service and maps the outcome to HTTP.**

26. **Behind sign-in, an endpoint with no authorization attribute requires a signed-in user, and each `[AllowAnonymous]`
    states its reason.**
    Take the user's ID from the authenticated principal, never from the request body.

27. **The OpenAPI document is committed, and a test fails when the API no longer matches it.**

28. **Each third-party source has one typed client, whose handler pipeline owns caching, rate limits, retries and the
    User-Agent.**
    Never retry a 4xx. Retry a 5xx with backoff, a few times at most. A refusal means a loop or a fault: find it, never
    raise the limit.

## Tests

29. **Tests use xUnit v3 and NSubstitute with its analyzers; records are constructed, never substituted.**
    Write a small fake by hand when its behavior matters to the test. A class setting up a substitute's `ValueTask`
    member suppresses CA2012, which no setup satisfies.

30. **Persistence tests run against the production database engine, never SQLite or the in-memory provider.**

31. **Test data has names: constants such as `ExpiredToken`, not bare values.**
