# Jobs is a package apart from Hosting

**Question.** `Hosting` began as scheduled and run-once jobs, then took what several packages needed and had no other
home: the strict settings, the key a signed-in person is known by, and the check for the build that writes an API's
document. `ServiceDefaults` and `Web.SignIn` used only those, so a package named for background work was where a
service's settings lived. Where should each half be?

**Choice.** The jobs, their board and lock, and the step timings move to `Meadowlark.Foundation.Jobs`, which references
`Hosting`. `Hosting` keeps what every host agrees on. The registration method is `AddJobsServices`, and the meter is named
for the new package.

The alternatives were to move the settings out instead, into a package of their own, which changes more code, every
service's settings included, and still leaves the person's key and the document build without a home; and to keep the
meter's old name, which spares a dashboard but names a package that no longer has any metrics.

**Reason.** Jobs are one subject with a configuration section, a board and metrics of their own, and fewer services use
them than have settings. A service made from the templates uses only what stays.

`Web` references `Jobs` for `MapJobBoard` alone. A package for one endpoint would cost more than the reference.

**Revisit** if `Web` is wanted without `Jobs`, or `Hosting` again gathers a subject with settings and services of its own.
