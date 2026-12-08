# Meadowlark.Foundation.Platform changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.2.0 (2026-12-08)

- **Added** `fileSystem.ReadAllText(path)` and `ReadAllLines(path)` read a file synchronously, for code that is
  synchronous itself, such as a parser run inside a script engine. Prefer `ReadAllTextAsync` wherever the caller can
  wait.
- **Added** `IConsole`, implemented by `ProcessConsole` and registered by `AddPlatformServices`: standard output, error
  and input, for a command-line tool to print its usage or read its input with `System.Console` banned.

## 0.1.1

The changes up to this version are in the repository's commit history.
