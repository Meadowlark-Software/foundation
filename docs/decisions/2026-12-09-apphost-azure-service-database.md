# The Azure service database runs here as AddServiceDatabase

**Question.** `AddServiceDatabase` adds a Postgres container, so an app host that publishes to Azure Container Apps
wrote its own flexible server, vault, connection string and migration job. The Azure counterpart lives in
`AppHost.Azure`, so an app host that never publishes to Azure takes none of Azure's packages. When the app host runs,
the counterpart must make exactly what `AddServiceDatabase` makes, and it needs one type that a service can be connected
to in either mode. How should it do both?

**Choice.** `AddAzureServiceDatabase` calls `AddServiceDatabase` itself when the app host runs, and adds the flexible
server, its vault, the database and the migration job as a Container Apps job only when it publishes. It returns an
`AzureServiceDatabase`: what both modes share (`Database`, `Migrations`, the role, its password and connection string),
`Local`, the `ServiceDatabase` run here, and `Server` and `Vault`, the Azure resources when published, each null in the
other mode. `WithServiceDatabase(AzureServiceDatabase)` hands a run-mode database to `AppHost`'s own overload.

The alternatives were Aspire's `AddAzurePostgresFlexibleServer(...).RunAsContainer()`, which makes its own container
from the Azure resource, so its names, administrator password parameter and volume would follow Aspire's choices rather
than `AddServiceDatabase`'s, and a data volume made by one could stop accepting the other's password; and widening
`ServiceDatabase` in `AppHost` to hold either server, which would break `Server.WithImageTag(...)` and similar calls
for every app host to give a type to the few that publish to Azure.

**Reason.** Calling `AddServiceDatabase` is the only way that cannot drift from it. The nullable members say plainly
which resources exist in which mode, and an app host that customizes one checks for it with `is { } server`, as it
would branch on the mode anyway.

The migration job is a manually started job, because a container app is started again whenever it exits, and Aspire 17
starts no job as it deploys. So `AddAzureServiceDatabase` adds a deploy step, `migrate-<name>`, that depends on the step
provisioning the job and that the steps provisioning the services' container apps depend on. It starts the job with
Azure Resource Manager's REST API and asks for the execution's status until it ends, with the credential Aspire deploys
with and an `HttpClient`; Aspire's own Azure package brings `Azure.Core`, so it takes no new package. The alternatives
were leaving the job to be started by hand after each deploy, which lets the services start against an older schema, and
`Azure.ResourceManager.AppContainers`, a package of its own for two requests. A deploy of the published Bicep without
`aspire deploy` still starts the job by hand.

**Revisit** if Aspire starts a job, or waits for one, as it deploys, and then remove the step; or if an app host needs
the Azure database published to somewhere other than Azure, such as Docker Compose, from the same call.
