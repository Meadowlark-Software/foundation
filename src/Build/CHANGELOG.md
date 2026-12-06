# Meadowlark.Foundation.Build changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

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
