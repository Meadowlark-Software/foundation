# Feedback on the shared agent rules

Found while setting up this repository from the drafts in `documents/agents/` (branch `plan-shared-agent-instructions`,
2026-12-03). Each entry cites the rule, says what happened, and suggests a change. To be taken back to `documents`.

Items 1 to 36 were folded into the shared rules on 2026-12-03 and are kept here as a record.

## Contradictions

1. *Folded into `documents`, 2026-12-03.* **`AGENTS 14` vs `csharp 16`, in tests.** `AGENTS 14` wants real files to test a file format; `csharp 16` bans
   `File` and `Directory` everywhere, tests included, and no `IFileSystem` exists yet. Here the tests read package files
   as embedded resources, which works only for files known at build time.
   *Suggest:* say how tests read repository files: embedded resources, or a real-disk `IFileSystem` from the planned
   package. Until that exists, allow `File` reads in test projects through a test-only banned list.

2. *Folded into `documents`, 2026-12-03.* **`AGENTS 2` vs rules that name packages.** `csharp 16` needs `Microsoft.CodeAnalysis.BannedApiAnalyzers` and
   `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`); `csharp 29` needs `xunit.v3`, `NSubstitute` and
   `NSubstitute.Analyzers.CSharp`. `AGENTS 2` still says to ask before adding each.
   *Suggest:* add to `AGENTS 2`: "Packages a shared rule names are already approved."

## Unclear

3. *Folded into `documents`, 2026-12-03.* **`AGENTS 13`, "Enforced by CA1707 in tests".** It can mean CA1707 on (no underscores, so names are PascalCase
   sentences) or off (allowing `Method_When_Then`). This repository turns it on everywhere.
   *Suggest:* "A test name is a PascalCase sentence about the property it checks. **Enforced by.** CA1707, in tests too."

4. *Folded into `documents`, 2026-12-03.* **`csharp 16`, banning `Environment` but allowing `Environment.NewLine`.** The banned API analyzer cannot allow one
   member of a banned type, so the ban is 25 member entries, and a member added to `Environment` in a later .NET is not
   banned until someone adds it.
   *Suggest:* keep the rule's obligation and let `BannedSymbols.txt` be the list; the detail sentence of APIs drifts from
   it.

5. *Folded into `documents`, 2026-12-03.* **`csharp 16`, what counts as ambient.** The rule names `Random.Shared` but not `new Random()`, which is seeded from
   the environment; names `File` and `Directory` but not `FileInfo`, `DirectoryInfo` or `FileStream`; allows "path
   string functions", but `Path.GetTempPath`, `Path.GetTempFileName` and `Path.GetFullPath` read the environment or the
   disk; and says nothing of `Process`. This repository also bans `FileInfo`, `DirectoryInfo`, `Thread.Sleep`, the
   timeout overloads of `Task.WaitAsync`, `CancellationTokenSource` and `PeriodicTimer`, and `DateTime.Today`, and
   leaves the rest allowed.
   *Suggest:* decide `new Random()`, `FileStream`, the `Path` members above and `Process`, then point at
   `BannedSymbols.txt`.

6. *Folded into `documents`, 2026-12-03.* **`csharp 7`, "internal unless another project uses them", in a library repository.** Here the users are other
   repositories. *Suggest:* "unless another project or a consuming repository uses them".

7. *Folded into `documents`, 2026-12-03.* **`csharp 8`, `11`, `12`, `13`, in test code.** Test helpers are naturally static (`PackageFile.ReadLines` reads an
   embedded file), which `csharp 12` ("a reader of a format is never static") forbids if it applies to tests.
   *Suggest:* state that the structure and type rules (`csharp 5`, `8`, `10` to `13`) apply to production code, and that
   test helpers may be static functions.

8. *Folded into `documents`, 2026-12-03.* **`csharp 2`, "tools are pinned in `.config/dotnet-tools.json`", with no tools.** This repository has none, so there
   is no manifest. *Suggest:* "Tools, if any, are pinned in …".

9. *Folded into `documents`, 2026-12-03.* **`writing-rules 10`, IDs frozen "once vendored".** `docs/agents/` here is a copy of drafts. If copying counts as
   vendoring, the draft numbers are now frozen. *Suggest:* numbers freeze when the sync script first vendors a file.

## Impossible to enforce as written

10. *Folded into `documents`, 2026-12-03.* **`csharp 4`, `5`, `7`, `13`, `14`, and `AGENTS 9`, "Enforced by" tests that a new repository does not have.** The
    dependency table, registration, sealed, type shape, null guard and citation tests do not exist yet anywhere shared,
    so a new repository is out of step with its rules from the first commit. This repository's `AGENTS.md` says so for
    its dependency table. *Suggest:* build these as the architecture test helpers package, and until then mark the
    `Enforced by.` lines as "when the project has it".

11. *Folded into `documents`, 2026-12-03.* **`AGENTS 17` and `GenerateDocumentationFile`, in tests.** xUnit needs public test classes, so every test fails with
    CS1591. A global analyzer config does not silence CS1591, though an `.editorconfig` section or `NoWarn` does; the
    build package adds `NoWarn` for test projects. *Suggest:* record the CS1591 suppression for tests in the template,
    with its reason, so no project rediscovers it.

## Wrong for a library repository, or for packaged build settings

12. *Folded into `documents`, 2026-12-03.* **`csharp 1`, "inherits the shared `Directory.Build.props` and `.editorconfig`".** A NuGet package cannot ship an
    `.editorconfig`, which is path-based, so the package ships analyzer severities and C# style as a global analyzer
    config, and `.editorconfig` keeps only formatting. Package props load after `Directory.Build.props`, so a repository
    cannot weaken them there, but a project file still can.
    *Suggest:* "Every project builds with the shared build settings (the build package, or `templates/dotnet/`) and does
    not weaken them."

13. *Folded into `documents`, 2026-12-03.* **`csharp 3` and packaged settings.** The package sets `LangVersion` to `latest` after `Directory.Build.props`, so a
    repository using `preview` must set it in each project file. Factor and Finch set `preview` in
    `Directory.Build.props` with no named feature; adopting the package silently switches them to `latest`, which may
    break their builds. Check both before they adopt it.

14. *Folded into `documents`, 2026-12-03.* **`AGENTS 19`, end to end for a package.** For a build package the end-to-end check is a consumer built against the
    packed package; it was run by hand here (RS0030, CA1305, IDE0011 and IDE0161 fired, `Environment.NewLine` passed)
    but nothing automates it. *Suggest:* for a package repository, the finish commands include building a sample
    consumer of each packed package.

15. *Folded into `documents`, 2026-12-03.* **Template detail, not a rule: naming rules need `dotnet_diagnostic.IDE1006.severity = error`** to fail the build;
    the rule's own `severity = error` is not reported by `dotnet build`. `templates/dotnet/` must include it.

## Missing

16. *Folded into `documents`, 2026-12-03.* **`commits 3` in an empty repository.** A pull request needs a base branch, so the first commit cannot go through
    one. Here the first commit is an empty root commit on `main`, made directly. *Suggest:* add to `commits 3`: "In an
    empty repository, the first commit is an empty root commit on the default branch."

17. *Folded into `documents`, 2026-12-03.* **Repository object format.** GitHub sets the object format per repository when it is created, and refuses a push
    in the other format. This repository was first created on GitHub as SHA-1 and re-initialized locally as SHA-256 to
    match `documents`, so the first push failed and the GitHub repository had to be recreated as SHA-256.
    *Suggest:* in the new-repository steps (not a rule): create the GitHub repository as SHA-256, then confirm the
    remote's own format with `GIT_TRACE_PACKET=1 git ls-remote <url>` (it prints `object-format=…`) before the first
    commit, never by comparing with another repository.

18. *Folded into `documents`, 2026-12-03.* **`csharp 15`, the shape of `Outcome`.** "An `Outcome` value on the result" does not say whether that is an enum
    per result record (Factor, Quartermaster) or a generic `Outcome<T>` (Owl). With every consumer on .NET 11, the
    maintainer chose neither: C# 15 unions replace a shared `Outcome` type, so this repository ships none. Tried on the
    .NET 11.0.100 SDK with `LangVersion` `latest`:
    - `public union FindQuoteOutcome(Quote, NotFound, Conflict);` converts each case implicitly, and a `switch`
      that misses a case reports CS8509, an error under `TreatWarningsAsErrors`; no discard arm is needed.
    - Returning or matching a type that is not a case does not compile.
    - `closed record` hierarchies switch exhaustively the same way; they suit cases that share data, while a union
      suits unrelated existing types, such as a contract record that should not inherit a result base.
    - A union is a struct holding one `object`: value-type cases box, and `default` holds null, which no diagnostic
      reports and which a `switch` turns into `SwitchExpressionException` at runtime.
    - An enum cannot carry data for each failure and does not stop code reading the value on a failure path; a generic
      `Outcome<T>` hides which failures an operation can produce. A union fixes both.

    *Suggest:* "An expected failure is a case of the union, or of the closed record hierarchy, that the operation
    returns; never `null`, a tuple, an `out` pair or a `default` union." Shared failure cases (`NotFound`, `Conflict`,
    `ValidationFailed`) with one mapping to HTTP `TypedResults` could later live here, once two projects share them.

## Found while setting up publishing

19. *Folded into `documents`, 2026-12-03.* **`commits 3` and releases.** It covers pushing and merging, but not pushing a tag or publishing a package, which
    here is what reaches the public. Pushing a release tag is a push, but an agent could read "push" as branches only.
    *Suggest:* "never push a branch or tag, merge, or publish without the maintainer's go-ahead".

20. *Folded into `documents`, 2026-12-03.* **Missing: pinning CI actions.** `csharp 2` pins package versions and tools, but nothing covers GitHub Actions,
    whose tags can be moved to new code. This repository pins each action to a commit SHA with the version in a
    comment. *Suggest:* a shared rule, or a `templates/` workflow, pinning third-party actions by SHA.

21. *Folded into `documents`, 2026-12-03.* **Project rules that every package repository needs.** Rules 1 and 3 of this repository's `AGENTS.md` (raise the
    version on a breaking change; release only by tag) would apply to any repository that publishes packages, but no
    shared file covers package repositories. *Suggest:* if a second package repository appears, a shared
    `packages.md`; until then they stay project rules.

## Found while writing the Platform and Architecture packages

22. *Folded into `documents`, 2026-12-03.* **`csharp 12` vs CA1822.** "A reader or parser of a format is never static", but the `Recommended` analysis mode
    reports CA1822 on any method that uses no instance data, so a stateless parser fails the build unless it is static.
    Here the parser takes the known project names as constructor state, which reads naturally. *Suggest:* say in
    `csharp 12` that a parser takes its configuration through its constructor, which also satisfies CA1822.

23. *Folded into `documents`, 2026-12-03.* **`csharp 13`, what the 20-method limit counts.** The check here counts every method a type declares, private
    helpers included, and applies to tests too. `IFileSystem` has 17 members, so an implementation with more than three
    helpers breaks the limit; `InMemoryFileSystem` reached 24 and was split, and so was a contract test class at 21.
    Both splits made the code better, but the rule should say what counts. *Suggest:* "A type declares at most 20
    methods, private ones and test methods included; properties and constructors do not count."

24. *Folded into `documents`, 2026-12-03.* **`AGENTS 3` at a seam over a framework API.** `IFileSystem` throws `FileNotFoundException` for a missing file,
    like `File` does; the maintainer chose that, so the seam swaps in without changing behavior. Read strictly,
    `AGENTS 3` makes a missing file an expected failure that should be a value. *Suggest:* an exception in `AGENTS 3`'s
    detail: "A seam over a framework API keeps the API's exceptions."

25. *Folded into `documents`, 2026-12-03.* **`AGENTS 9`, citations in test data.** The citation check reads comments and string literals, as the rule says
    ("messages ... cite nothing"). Its own tests need rule IDs as input data, so that file is a listed exception, and
    the check's documentation could not quote an example ID. *Suggest:* state that test inputs may contain citations,
    or keep the exception mechanism and say so.

26. *Folded into `documents`, 2026-12-03.* **`csharp 7`, xUnit v3's generated entry point.** Every xUnit v3 test assembly contains an unsealed class in
    `Xunit.AutoGenerated`, with a new name on each build and no generated-code attribute, so a sealed test over a test
    assembly fails unless it filters that namespace out. *Suggest:* note it beside the sealed test in the template.

27. *Folded into `documents`, 2026-12-03.* **`csharp 5`, `AGENTS 2`: DI abstractions are in the .NET 11 framework.** Referencing
    `Microsoft.Extensions.DependencyInjection.Abstractions` from a `net11.0` project fails the build with NU1510 (the
    package is pruned as part of the framework). So `Add<Project>Services` needs no package, and the approval asked
    for was moot. *Suggest:* note in the template that libraries on .NET 11 reference no DI package.

28. *Folded into `documents`, 2026-12-03.* **`csharp 16`, "Tests use `FakeTimeProvider`".** That type is in the `Microsoft.Extensions.TimeProvider.Testing`
    package. These tests needed only a fixed clock, so they use a three-line hand-written `TimeProvider`, as
    `csharp 29` allows. *Suggest:* "Tests use `FakeTimeProvider` when time must advance; a fixed clock may be written by
    hand."

29. *Folded into `documents`, 2026-12-03.* **`writing-rules 17`, "6 KB".** This repository's `AGENTS.md` reached 6,022 bytes, which is over 6,000 but under
    6,144. *Suggest:* state the budget in bytes or KiB.

## Found while aligning with the revised rules

30. *Folded into `documents`, 2026-12-03.* **`csharp 16`, `Path.GetFullPath`.** Only the one-argument overload reads the current directory; with an explicit
    base path it is a pure string function, which `InMemoryFileSystem` and the source checks use. So
    `BannedSymbols.txt` bans `Path.GetFullPath(string)` and allows `Path.GetFullPath(string, string)`, as it allows the
    seeded `Random` constructor and `FileStream` over a `SafeFileHandle`. The one-argument form and `Path.GetTempPath`
    are needed inside `PhysicalFileSystem` and `ProcessEnvironment`, which suppress RS0030 for the whole file, so the
    bans hold in practice. *Suggest:* name "the one-argument `Path.GetFullPath`" in the rule's detail.

31. *Folded into `documents`, 2026-12-03.* **The `csharp.md` intro and test-support libraries.** The intro exempts tests from rules 8 and 10 to 12, but
    `Platform.Testing`, `Architecture` and `Architecture.Xunit` ship as production code whose only callers are tests,
    so this repository still overrides `csharp 5`, `11` and `12` for them. *Suggest:* extend the exemption to libraries
    used only by tests, which would remove those overrides; or keep the overrides as the expected way.

32. *Folded into `documents`, 2026-12-03.* **Project rule 1 before a first release.** The bans in this branch raised `Meadowlark.Foundation.Build` to 0.2.0,
    and the sealed check change raised `Meadowlark.Foundation.Architecture` to 0.2.0, though no 0.1.0 was ever
    published. *Suggest:* if the rule moves to a shared `packages.md`, say it applies from a package's first release.

## Found while adding the hosting packages

33. *Folded into `documents`, 2026-12-03.* **`csharp 19`, "only the composition root reads configuration".** `ServiceDefaults` exists to be called from a
    composition root, so `AddServiceDefaults` binds the `Health` section and checks the OTLP endpoint itself, as Aspire's
    template does. `Hosting` binds nothing: the composition root binds `JobSettings`, which keeps that package free of
    the configuration binder. *Suggest:* say that a registration method on `IHostApplicationBuilder` may bind its own
    options section, since it runs as part of the composition root.

34. *Folded into `documents`, 2026-12-03.* **`csharp 5`, "an `Add<Project>Services` method".** `ServiceDefaults` keeps Aspire's name `AddServiceDefaults`,
    which every Aspire user knows, and `Hosting` adds `AddScheduledJob<T>` and `AddRunOnceJob<T>` beside
    `AddHostingServices`, since a job type is the consumer's. The registration check flagged the factories the
    framework registers for `ValidateOnStart`, so it now flags a factory only for the library's own service types
    (Architecture 0.3.0). *Suggest:* allow per-type registration methods beside `Add<Project>Services`, and say the
    check applies to a library's own registrations only.

35. *Folded into `documents`, 2026-12-03.* **`csharp 5`, "only a composition root builds a container".** The health server builds a small `WebApplication`
    of its own, so probes stay off the service's pipeline. That is a second composition root inside a library.
    *Suggest:* allow it for a server that a library hosts apart from the application's own.

36. *Folded into `documents`, 2026-12-03.* **No rule limits a type's public surface to what its consumers use.** Reviewing the hosting packages before merge
    found the same gaps in several places, none caught by a rule or check:
    - `IJobBoard` let any reader write to the board. Now it has only `Snapshot()`, and the hosts write through an
      internal `IJobRecorder`.
    - `JobPass` had a public constructor and a public `JobCadence` enum, which allowed combinations its factories never
      make, such as `Again` with a wait, and needed an unknown-enum error path. Now it is made only by `After`, `Every`
      and `Again`, and its cadence is private.
    - `JobStatus` was a positional record of 12 parameters, despite `csharp 9`'s `required` or `init` properties.
    - Members that only tests used, such as `StepTimings.Steps`, were public.

    *Suggest* a rule in `csharp.md` under Types: "**Expose only what a consumer uses: members only the library or its
    tests use are `internal`; a value with a few valid shapes is built only through named factories, with its
    constructor and discriminator private; and a writer the library alone uses sits behind an internal interface,
    with a read-only public one.**" Also say in `csharp 9` that positional records are for three parameters at most.
    For packages it could be enforced with `Microsoft.CodeAnalysis.PublicApiAnalyzers`, whose `PublicAPI.*.txt` files
    make every change to the public surface show in review.

## Found while adding the Angular packages

37. **`angular 1`, "the shared `tsconfig.json`, `eslint.config.js` and `.prettierrc.json`".** Each client copied the
    files from `templates/angular/`, and the copies drifted: on 2026-12-03 factor's and finch's `eslint.config.js`
    differed from the template by about 50 lines each, without the clock bans of `angular 13`, the exhaustive-switch
    rule of `angular 8` or the 300-line limit of `angular 7`. The settings are now the npm package
    `@meadowlark-software/angular-config`, ported from the template as of `documents` commit `dbadd11`. *Suggest:*
    "Every client takes its compiler, lint and format settings from `@meadowlark-software/angular-config`, and does not
    weaken them," with **Enforced by.** the package. Replace `templates/angular/` with the four short files that point
    at the package, as its README shows, so there is one copy to change.

38. **`angular 13`, "the project's injected clock".** Each client had to write its own, and factor's `injectNow` reads
    `Date.now()` directly, which its lint settings did not yet ban. `@meadowlark-software/angular` now has `Clock`, and
    `@meadowlark-software/angular/testing` has `FakeClock`. *Suggest:* name them: "Read the time from `Clock` in
    `@meadowlark-software/angular`; tests use `FakeClock`."

39. **`AGENTS 2`, approved packages, for npm.** `angular 11` and `12` name Vitest, Testing Library, axe and fast-check,
    which are approved by them, but the Angular framework, ng-packagr for a library, and the lint and format tools
    the template configures are named by no rule. *Suggest:* say in `angular.md` that the packages its template or
    rules name, and those an Angular CLI workspace needs to build, are approved.

## Found while adding the Build analyzers

40. **`AGENTS 13` and the C# naming rules, abbreviations.** No rule says how to write an abbreviation in a name. Five
    test names here wrote `IOException` and `EF`, which `dotnet build` accepted and Rider reported as naming errors, so
    the build and the IDE disagreed. `Meadowlark.Foundation.Build` now reports them as `MF0001`.
    *Suggest:* add to the C# naming rule: "An abbreviation of two or more letters is written as a word: `IoException`,
    `ParseUrl`. **Enforced by.** `MF0001`, from `Meadowlark.Foundation.Build`."

41. **`csharp 7`, `9`, `13`, `14` and `AGENTS 9`, what enforces them.** The sealed, size, null guard and citation rules
    were enforced by checks in `Meadowlark.Foundation.Architecture`, which a repository had to call from a test, with
    lists of exceptions. They are now analyzers in `Meadowlark.Foundation.Build`, `MF0002` to `MF0005`, which every
    project runs and the IDE shows while typing; an exception is a `#pragma` or `[SuppressMessage]` with its reason.
    `csharp 9`'s limit of three positional parameters, which nothing enforced, is `MF0006`.
    *Suggest:* change those rules' **Enforced by.** lines to the `MF` IDs, and the opening of `csharp.md` to say the
    Build package's analyzers enforce them, with only the dependency table and registration checks left in
    `Meadowlark.Foundation.Architecture`.

42. **`csharp 8`, `10` and `12`, and which code is a test.** The opening of `csharp.md` says rules 5, 8 and 10 to 12 do
    not apply to tests or to libraries only tests use, but a tool cannot tell the second kind apart. Such a library now
    sets `IsTestSupportProject` in its project file, and the Build package's analyzers skip it and every project with
    `IsTestProject`. `MF0007` enforces `csharp 8`'s naming ("never `PriceSourceImpl` or `DefaultPriceSource`"), `MF0008`
    `csharp 10`, and `MF0009` `csharp 12`'s "no static holds mutable state". The interface `csharp 8` asks for, and
    `csharp 11`, need judgment about what has behavior, and stay unenforced.
    *Suggest:* say in `csharp.md` that a library only tests use sets `IsTestSupportProject`, and add the `MF` IDs to
    those rules' **Enforced by.** lines.
