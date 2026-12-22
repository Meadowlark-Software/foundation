# Web.Testing references Web

**Question.** Every slice's endpoint tests built a pipeline of their own, about forty lines with a hand-written
middleware turning headers into claims. The tests ran behind a pipeline the service does not use, without its cross-site
guard, security headers, or rate limits. Where should a test site that runs the service's own defaults live?

**Choice.** `Meadowlark.Foundation.Web.Testing` references `Meadowlark.Foundation.Web` and provides `ApiSite`, which
calls `AddWebDefaults` and `UseWebDefaults` itself, with a test sign-in and the same fallback policy as
`AddCookieSignIn`.

The alternatives were a third package, `Web.Testing.Api`, which would add a package to release and pin for one class;
and an `ApiSite` that takes the pipeline from the test, as `LoopbackSite` does, which leaves each slice to call the
defaults and register the sign-in correctly, which is the code this choice removes.

**Reason.** A test package that depends on the package it tests is the usual shape, and every repository that uses
`Web.Testing` already references `Web`. Running the defaults from the package keeps a slice's tests behind the
pipeline the service runs as that pipeline changes.

**Revisit** if a service wants `LoopbackSite` without `Web`, such as a worker with only health probes; then split
`ApiSite` into a package of its own.
