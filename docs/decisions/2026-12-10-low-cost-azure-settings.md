# Low-cost Azure settings are calls an app makes, and the ingress network is not the default

**Question.** Apps deployed to Azure Container Apps hand-wrote the same settings to cost little while idle: the Log
Analytics workspace's retention and daily cap, the smallest Postgres flexible server, and the network Container Apps'
ingress reaches the API from. How should `AppHost` and `AppHost.Azure` offer them, and should the ingress network
replace `PublishBehindContainerAppsIngress()`'s trust of any sender?

**Choice.**

- `WithLogAnalyticsLimits(retentionInDays, dailyCapInGb)` on the Container Apps environment, with no defaults: the
  retention is what an app's privacy policy states, and the cap is a choice about its bill.
- `WithLowestCost(backupRetentionInDays = 7)` on the flexible server's builder, not an option of
  `AddAzureServiceDatabase`, so it also serves a server made with `AddAzurePostgresFlexibleServer`, and an app calls it
  as it already called `database.Server?.ConfigureInfrastructure`. It changes the nested settings in place, so a setting
  the app made before, such as storage's auto-grow, is kept, and one made after wins.
- `ContainerAppsBuilderExtensions.IngressNetwork`, `100.100.0.0/16`, a documented constant in `AppHost` beside the
  method it is passed to. The parameterless `PublishBehindContainerAppsIngress()` keeps trusting any sender.
- The templates use none of them: a new repository publishes to no particular target and references only `AppHost`,
  so it gives no Container Apps environment or flexible server to call them on.

**Reason.** Azure does not document where the ingress's requests come from. It reserves `100.100.0.0/17` and three `/19`s
after it for a workload-profile environment's own infrastructure, the kind Aspire makes, and a deployed service in one
joined to a virtual network saw its ingress there; nothing shows the same holds for every environment. Trusting any
sender is right wherever only the ingress can reach the container, whatever its address, while trusting a wrong network
would make every visitor look like the ingress and every request look like plain HTTP, with nothing failing to say so.
Making the network the default would change, untested, an app that deploys without a virtual network and relies on the
parameterless call.

Aspire 17's flexible server already has every setting `WithLowestCost` makes, with 7 days of backups, so the call
changes no app's Bicep today. It is kept as a statement that the server should stay cheapest, so an upgrade of Aspire
that changes its defaults does not change the bill.

**Since then.** In 0.16.0 the parameterless call is `PublishBehindContainerAppsIngressTrustingAnyProxy()`, so the app host
says what it trusts; what each call sets is unchanged.

**Revisit** if Azure documents the ingress's source range, or a deploy without a virtual network shows its ingress in
`100.100.0.0/16` too: then the parameterless call could trust that network, as a breaking change to `AppHost`. Revisit
the templates' choice if they gain an Azure Container Apps target.
