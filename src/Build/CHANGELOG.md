# Meadowlark.Foundation.Build changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Changed** IDE0130 is an error: a file's namespace must be its project's root namespace followed by the folders it
  sits in, as Rider and Visual Studio already suggest.
- **Changed** A constant, a field or a local alike, must be PascalCase (IDE1006), so the build and Rider, which
  otherwise wants local constants in camelCase, agree.
- **Upgrading** Move each reported type into the namespace its folder gives, and update the `using` directives that
  name its old one; or, where a folder should not be part of the namespace, move the file.
- **Upgrading** Rename each reported constant in PascalCase, such as `const string source` to `Source`.

## 0.6.1 (2026-12-08)

- **Added** A code fix for `MF0006` names each argument passed by position after the parameter at its position, so
  "Fix all" in the IDE, or `dotnet format analyzers --diagnostics MF0006`, names a repository's calls at once. Several
  arguments of an expanded `params` parameter become one collection expression, or for a `params` array an array
  creation where that would bind another constructor or before C# 12. A call is named only if it still builds the
  record with the same constructor and compiles.

## 0.6.0 (2026-12-08)

- **Changed** `MF0010` also reports a comment citing a plan named `<anything>-plan.md`, such as `docs/suite-plan.md`,
  as it reported `plan-<anything>.md`.
- **Changed** `MF0006` reports a call that builds a positional record of more than three parameters with any argument
  passed by position, instead of the record's declaration, which named arguments make harmless.
- **Changed** `System.Console`'s ban points to `IConsole` from `Meadowlark.Foundation.Platform`.
- **Upgrading** Name every argument of each newly reported call, and remove the `MF0006` suppressions on records'
  declarations, which no longer report anything.
- **Upgrading** Say the fact each newly reported comment cites a `*-plan.md` file for, as for the plan files `MF0010`
  reported before.

## 0.5.0 (2026-12-06)

- **Changed** MF0003 no longer asks for a comment on a `!` in tests and libraries only tests use, which `csharp 14` no
  longer requires there; it still reports null guards in them. A repository that turned MF0003 off in its tests can
  turn it back on.

- **Added** MF0010 reports a comment that cites a plan or a decision record by its file or folder, such as
  `docs/plan-deletion.md` or `docs/decisions/`, an error like MF0005.
- **Upgrading** Rewrite each comment MF0010 reports to say the fact the plan or record holds. To do that over time, add
  `MF0010` to `NoWarn` where the comments are, and list them as existing code not to copy.

- **Fixed** MF0001 reads a capital before a digit as the start of a code, so `AP2Factory` ("a P2 factory") is no
  longer reported; `MaxUTF8Length` still is.
- **Fixed** MF0003 accepts the comment of a `!` at the end of a chain over several lines on the line of the `!` or the
  line above it, as well as on the line above the chain.

## 0.4.1 (2026-12-06)

- **Changed** MF0004 no longer counts test methods, those with xUnit's `Fact` attribute or one derived from it such as
  `Theory`, toward a type's method limit; helpers and the line limit still count.
- **Changed** Test projects and packages used only by tests may use `System.IO.File`, `Directory`, `FileInfo`,
  `DirectoryInfo`, `FileStream` and `Path.GetTempPath`; the bans moved to `BannedSymbols.Files.txt`, which applies to
  the rest.
- **Changed** CA1716 and CA1062 are off, and CA1848 and CA1873 only suggest, so Visual Basic keywords in names, missing
  null guards and log calls without `LoggerMessage` no longer fail the build.

## 0.4.0

The changes up to this version are in the repository's commit history.
