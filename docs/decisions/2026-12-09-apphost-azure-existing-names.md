# An existing Azure service database is taken over by its names, published only

**Question.** `AddAzureServiceDatabase` names the published server, its vault and the migration job from the service's
name, and Azure names each resource from its name in the app host. An app deployed before it used the method, with
Aspire's own calls under other names, would get a new, empty server beside the one holding its data. How should such an
app take over what it has?

**Choice.** An `AzureServiceDatabaseNames` record, passed as a last optional parameter, names the server, the vault, and
the migration job; each null keeps the default. The names apply only when the app host publishes. The administrator's
parameters follow the server's name, as Aspire makes them. The database on the server stays `<name>` and the services'
connection string stays `ConnectionStrings__<name>-db`, so an app that takes over a database chooses `name` to match the
database and reads the connection string under its new name.

The alternatives were adding the names to `ServiceDatabaseOptions`, in `AppHost`, which would give `AddServiceDatabase`
options that mean nothing to a container and release two packages for one; applying them also when the app host runs,
which needs the same names in `AddServiceDatabase`, where nothing depends on them; and an option for the database
resource's name, which would give a service a different connection string name in each mode.

**Reason.** Only the published resources hold data that cannot be recreated. A connection string name read by the
services is code, changed in the same pull request that takes the database over.

**Revisit** if an app needs a database on the server named other than its service, or needs its run-mode names to match.
