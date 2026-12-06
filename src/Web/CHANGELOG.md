# Meadowlark.Foundation.Web changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Fixed** An error answered by an `IExceptionHandler` of the service's own with only a status, such as a 503, is
  given a problem body, as the README says, instead of going out empty. `UseProblemAnswers` now runs the status code
  pages outside the exception handler.
- **Upgrading** A service that ran `UseStatusCodePages` outside `UseProblemAnswers` itself, to get those bodies, can
  drop it.

## 0.1.0

The changes up to this version are in the repository's commit history.
