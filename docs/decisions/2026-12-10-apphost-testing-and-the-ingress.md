# ProjectHost has a package of its own, and the ingress helper is in AppHost.Azure

**Question.** `AppHost` carried `ProjectHost`, about 470 lines that only tests call, into every app host. It also
carried `PublishBehindContainerAppsIngress`, which acts only on Azure Container Apps, and so recognized a Container Apps
environment by comparing its type's name with a string, to keep Azure's packages out of an app host that never
publishes there. Where do the two belong?

**Choice.**

- `ProjectHost` and `ProjectHostOptions` are in `Meadowlark.Foundation.AppHost.Testing`, in the same namespace. It
  references `Aspire.Hosting` and, since 2026-12-22, `Aspire.Hosting.Testing`, with which it builds a published app host's
  model. `ProjectHost` uses nothing of `AppHost`'s. Its tests are in
  `AppHost.Testing.Tests`.
- `ContainerAppsBuilderExtensions` is in `Meadowlark.Foundation.AppHost.Azure`, which references Aspire's Container Apps
  package and tests for `AzureContainerAppEnvironmentResource` directly.

**Reason.** A package a production app host references should carry only what the app host runs, as `Web.Testing` and
`Platform.Testing` already keep test code apart. Every other helper that acts on Container Apps is already in
`AppHost.Azure`, and an app host that publishes there references it anyway; the string comparison was the one place a
rename in Aspire could silently turn a helper off.

**Revisit** if `AppHost.Testing` comes to need `AppHost`'s own conventions, or if a second cloud's helpers appear.
