# Readiness leaves out tagged checks

**Question.** `/health/ready` ran every registered check. A service with one replica that serves a static site and
endpoints that need no database left rotation entirely whenever Postgres was down, because Aspire.Npgsql's check
failed. How should a service choose which checks readiness runs?

**Choice.** `/health/ready` runs every check except those tagged `HealthEndpoints.NotForReadinessTag`
(`not-for-readiness`). `ExcludeFromReadiness(names)` on `IHealthChecksBuilder` adds the tag, in a `PostConfigure` of
`HealthCheckServiceOptions`, to checks another package registered, and stops the process from starting when a name
matches no check.

The alternatives were a `ready` tag that readiness requires, which would silently drop from readiness every check
without it, those of Aspire's client integrations and consuming services included, so that each would have to be
found and tagged on upgrade; and a `Health:ReadyExcludeTags` or check-name setting, which moves a choice about what
the code needs into configuration, where a misspelled name is found only by an outage.

**Reason.** Excluding keeps every existing check in readiness, so an upgrade changes nothing until a service opts out,
and the version is a patch. The safe default is that a connection counts toward readiness. Leaving one out is the rarer,
deliberate choice, so that is the one a service states.

**Revisit** if most services end up excluding most of their checks; then a required `ready` tag would take fewer
declarations.
