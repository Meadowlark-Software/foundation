# Azure gives a service its allowed hosts from its endpoint, and the data protection vault purge protection by default

## Allowed hosts

**Question.** `Meadowlark.Foundation.Web` refuses to start outside Development without `AllowedHosts`, so every app
published to Azure Container Apps hand-writes the host name Azure gives its API. Where does `WithAzureAllowedHosts` take
that name from: the host of the service's endpoint, or the environment's
`AZURE_CONTAINER_APPS_ENVIRONMENT_DEFAULT_DOMAIN` output with the service's name before it?

**Choice.** The host of the service's `http` endpoint, `EndpointProperty.Host`. The method takes other names as
`ReferenceExpression`s, appended after it with `;`, and applies only to a service published to Container Apps.

Published, the two give the same Bicep for an external endpoint, `'<app>.${…default_domain}'`. They differ for an
endpoint that is not external: the endpoint's host is `<app>.internal.<domain>`, the name other apps in the
environment call it by, while the domain output always gives the external form, which such an app is never reached
by. The endpoint's host is also what Aspire gives every resource that references the endpoint, so the allowed host
and the address others call stay the same if Aspire changes how it names apps; and it needs no builder for the
environment or the name of one of its outputs, which Aspire does not expose as a constant.

The alternatives were the domain output, as Quartermaster writes it, which is wrong for an internal app and ties the
method to the environment's output names; and taking an endpoint as a parameter, which every caller would pass as
`api.GetEndpoint("http")`, the one Aspire publishes as the container app's ingress.

**Reason.** The endpoint's host is right for both kinds of ingress, is what Aspire uses for references, and gives the
caller the least to pass.

**Revisit** if a service needs its ingress on an endpoint not named `http`, or Aspire writes the endpoint's host as
anything other than the app's name under the environment's domain.

### The template

The template's app host keeps its `<name>-allowed-hosts` parameter. It references only `Meadowlark.Foundation.AppHost`,
publishes to no environment in particular, and the parameter works for any, Docker Compose included. Calling
`WithAzureAllowedHosts` would add `Meadowlark.Foundation.AppHost.Azure`, and with it Aspire's Azure hosting packages,
to every new repository, and would still need the parameter for a deployment anywhere but Container Apps. A repository
that publishes to Container Apps adds the package for `AddAzureServiceDatabase` anyway, and replaces the parameter then.

**Revisit** if the template gains a Container Apps environment of its own.

## Purge protection

**Question.** Losing the Key Vault key `WithKeyVaultDataProtection` wraps the data protection keys with signs everyone
out and leaves whatever the keys protected unreadable. Should the vault have purge protection by default, given that
Azure never turns it off and keeps a deleted vault's name for its retention period?

**Choice.** On by default when published, for the vault given to `WithKeyVaultDataProtection`. An app opts out with
`KeyVaultDataProtectionOptions { PurgeProtection = false }`, an options record rather than a `bool` parameter, so adding
an option later is not a breaking change. Purge protection belongs to the vault, so every service given the same vault
must ask for the same; the first call decides and a later one that differs stops the app host, rather than one silently
overruling the other. Turned off, the property is left out of the Bicep, as Azure refuses `false`. A vault published as
existing is left as it is.

The alternatives were leaving it to each app's `ConfigureInfrastructure`, as Factor does, which an app may forget until
it loses the key; and turning it on whenever any service asks, which would make an explicit opt-out mean nothing when
another call is left at the default.

**Reason.** The maintainer's decision: the loss is permanent and the cost, a reserved name for 90 days after a
teardown, is small and documented.

**Revisit** if apps routinely tear down and remake their production vaults, or Azure lets purge protection be turned
off.
