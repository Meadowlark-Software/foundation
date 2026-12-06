# Meadowlark.Foundation.Web changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Added** `RateLimits.Costly`, a policy for endpoints that cost much more than a read: `RateLimits:CostlyPermitsPerMinute`
  requests a minute from each person or address, 30 unless set.
- **Added** A cap on how many of one person's, or address's, requests are under way at once: `RateLimits:RequestsAtOnce`
  (8 unless set), with `RateLimits:RequestsWaiting` more waiting for a place (32 unless set).
- **Added** A limit on the client's files, counted by address: `RateLimits:FilePermitsPerMinute` a minute, 300 unless
  set. They were not counted before.
- **Added** A 429 is a problem whose `retryAfterSeconds` (`Problems.RetryAfterSecondsMember`) says how many seconds to
  wait, as `Retry-After` does.
- **Upgrading** A service that answered more than 8 requests at once from one person, or 300 of the client's files a
  minute from one address, raises `RateLimits:RequestsAtOnce` or `RateLimits:FilePermitsPerMinute`. One that replaced
  the package's limits for these can drop its own and use the settings and `RateLimits.Costly`.
- **Fixed** An error answered by an `IExceptionHandler` of the service's own with only a status, such as a 503, is
  given a problem body, as the README says, instead of going out empty. `UseProblemAnswers` now runs the status code
  pages outside the exception handler.
- **Upgrading** A service that ran `UseStatusCodePages` outside `UseProblemAnswers` itself, to get those bodies, can
  drop it.

## 0.1.0

The changes up to this version are in the repository's commit history.
