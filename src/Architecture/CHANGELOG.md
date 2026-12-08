# Meadowlark.Foundation.Architecture changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.7.1 (2026-12-08)

- **Fixed** `RegistrationCheck` reported a typed client, registered with `AddHttpClient<TClient>` or
  `AddHttpClient<TClient, TImplementation>`, as a factory lambda, though the framework registers every typed client
  through a factory of its own. A typed client now counts as registered by type, and so do the implementations of the
  interface it is registered as.
- **Changed** `RegistrationCheck` counts a type a factory makes as registered: an implementation of one of the
  library's interfaces that a public method of a registered type returns, or returns a task of, such as a reader made
  for a path given at run time. Before, giving such a type an interface, as `csharp 8` asks, made the check report it.

## 0.7.0 (2026-12-07)

- **Changed** Each violation names its subject once: `Location` names it, and `Message` no longer repeats it, so a
  failure reads "src/Tools/Tools.csproj: is not in …" rather than "src/Tools/Tools.csproj: src/Tools/Tools.csproj is
  not in …". The registration, solution and package-free checks' messages lose their leading subject.
- **Upgrading** A test that asserts on a violation's `Message` from the registration, solution or package-free check
  drops the subject from the start of the expected text, or asserts on `ToString()`, which still starts with it.

## 0.6.0 (2026-12-06)

- **Added** A dependency table row may name several projects in its first cell, such as `` `Messaging`, `Shared` ``;
  each gets the row's references. Before, only the first was read.
- **Added** An exact row whose references cell starts with "also" adds to the references of the pattern row its project
  matches, instead of repeating them.
- **Changed** A references cell that names no project in backticks is reported unless it says "none" or "no project",
  since words such as "anything" allowed nothing.
- **Changed** A slice row, such as `X.Services`, whose references name a project the row itself covers is reported,
  since every slice's project could then reference that one. A wildcard row such as `*` is not.
- **Upgrading** Write "none" in each references cell that allows no project and names none, and move an exception
  written inside a slice row's cell to an exact row of its own, with "also" to keep the pattern row's references.

## 0.5.0

The changes up to this version are in the repository's commit history.
