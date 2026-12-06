# Meadowlark.Foundation.Architecture changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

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
