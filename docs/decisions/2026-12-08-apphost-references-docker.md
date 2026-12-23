# AppHost references Aspire.Hosting.Docker

**Question.** `WithHealthProbes` gives a service published to Docker Compose a healthcheck, which only the types of
`Aspire.Hosting.Docker` can set; Aspire's Compose publisher does not turn probes into healthchecks. `AppHost` keeps
`Aspire.Hosting.Azure.AppContainers` out, and recognizes a Container Apps environment by its type's name, so an app host
that never publishes to Azure does not take Azure's packages. Should it keep Docker's out the same way?

**Choice.** `AppHost` references `Aspire.Hosting.Docker`, at the version of `Aspire.Hosting`, and adds the healthcheck
as a `DockerComposeServiceCustomizationAnnotation`, only for a service published to a Compose environment, since
Aspire stops a publish that customizes a Compose service with no Compose environment.

The alternatives were building the customization by reflection from the type names, which would need the delegate, the
service, and the healthcheck types by name and fail only at publish if Aspire renamed one; and a separate
`AppHost.Docker` package, a fourth app host package for one healthcheck.

**Reason.** `Aspire.Hosting.Docker` depends on nothing `Aspire.Hosting` does not already bring, so it costs a consumer
one assembly, where the Azure packages bring Azure.Provisioning and its own dependencies. Referenced, the compiler
checks every type the healthcheck uses.

**Revisit** if `Aspire.Hosting.Docker` gains dependencies of its own, or Aspire's Compose publisher turns probes into
healthchecks itself.
