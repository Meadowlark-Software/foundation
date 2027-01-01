# Apps are published only to Docker Compose, and Azure support is removed

**Question.** Every app that uses these packages runs on one shared server, from Docker Compose. `AppHost.Azure` and
`DataProtection.Azure` still supported Azure Container Apps, which no app is deployed to. Should they stay?

**Choice.** Both are removed, with the guide to the flood shut-off. They are no longer published; the versions already
on nuget.org stay there. `PublishTarget` is internal again. `ServiceDatabaseConventions` stays public, because an app
host that adds a role of its own uses it.

The helpers for Compose still do nothing for a service that is bound to another compute environment, and `AppHost.Tests`
checks it with an environment of its own. `KeyProtectionWay` stays, so an app can encrypt its keys another way.

Keeping the packages unused was the alternative.

**Reason.** Each app kept a second app host for Azure, with its own tests, scripts, and guide, that nothing ran. Each
change to an app host was made and tested twice, and Aspire's Azure packages were updated for nobody.

This ends the decisions about Azure before it: `2026-12-09-apphost-azure-*`, `2026-12-10-low-cost-azure-settings`,
`2026-12-25-deploy-steps-for-container-apps`, and `2026-12-27-flood-shut-off`.

**Revisit** if an app needs more than one server, or must run where no server is kept. The packages are in this
repository's history, last at 0.33.0.
