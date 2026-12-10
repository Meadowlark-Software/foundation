# Meadowlark.Foundation.AppHost changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Added** `ServiceDatabaseConventions`, the application role, its password parameter and the variables the migration
  job reads them from, for a package that adds the service database on another server, and
  `PublishTarget.EnvironmentOf`, the compute environment a resource is published to. Both were internal, compiled into
  `Meadowlark.Foundation.AppHost.Azure` as source.

## 0.6.0 (2026-12-10)

- **Added** `ContainerAppsBuilderExtensions.IngressNetwork`, `100.100.0.0/16`, the network Azure Container Apps'
  ingress reaches a container from in the environments Aspire makes, to pass to
  `PublishBehindContainerAppsIngress(ingressNetwork)` in place of an app's own constant. The parameterless call still
  trusts any sender.

## 0.5.0 (2026-12-09)

- **Added** `api.WithClient(name, appDirectory, buildDirectory)` gives a service its JavaScript client from the same
  origin. Run, the client's development server runs as `name` with its `start` script, after the service, on an
  external HTTP endpoint whose port it is told in `PORT`, with the service's address to pass the API's paths on to.
  Published, to Azure Container Apps or Docker Compose alike, the client is built in a Node.js image and
  `buildDirectory`, such as `dist/orders-app/browser`, is copied into the service's image as `wwwroot`; the client is
  not deployed. `ClientOptions` gives another run script, a fixed development port, a development server that starts
  beside the service rather than after it, or a Dockerfile of the client's own and the directory it builds from. The
  package now brings `Aspire.Hosting.JavaScript`.
- **Upgrading** An app host that started the client's development server only when run, and called
  `PublishWithContainerFiles` with a `ContainerFilesSourceAnnotation` when published, replaces both with
  `WithClient`; a service project that built the client in its own publish targets can drop them.
- **Added** `WithCertificateDataProtection()`, which, published to Docker Compose, mounts the PFX file the parameter
  `data-protection-certificate-file` names on the Docker host, read-only, at `/run/secrets/data-protection.pfx`, and sets
  `DataProtection__Protection=Certificate`, `DataProtection__CertificatePath` and `DataProtection__CertificatePassword`,
  from the secret parameter `data-protection-certificate-password`. Every service it is called for shares the two
  parameters, which are added only when a service is published to Compose, so a deploy to anywhere else never asks
  for them. Run here, or published anywhere else, it changes nothing.

## 0.4.0 (2026-12-09)

- **Changed** `WithHealthProbes()` keeps the health endpoint internal when the app host runs too, not only when it is
  published, even when `WithExternalHttpEndpoints()` is called after it. It is still put back to internal as the app
  starts, so a model read without starting the app sees it internal only when `WithExternalHttpEndpoints()` is called
  first.
- **Upgrading** An app host that called `WithHealthProbes()` after `WithExternalHttpEndpoints()`, or kept a comment
  saying to, may call them in either order.

## 0.3.0 (2026-12-08)

- **Changed** `WithHealthProbes()`, published, fixes the health endpoint's port in the container at 8081, so the
  platform's probes know where to ask, and keeps the endpoint internal even when `WithExternalHttpEndpoints()` is called
  after it, so the ingress never offers it and Azure Container Apps, which takes one external endpoint, publishes the
  service. Published to Docker Compose, the service also gets a healthcheck that asks `/health/live` every 30 seconds
  with bash's `/dev/tcp`, as the .NET images have no curl; one the app host sets with `PublishAsDockerComposeService`
  is kept. A port the app host moves with `WithEndpoint("health", …)` is the one the healthcheck asks, and publishing
  stops when the health port is another endpoint's too. Run here, nothing changes. The package now brings
  `Aspire.Hosting.Docker`.
- **Added** `WithHealthProbes(options)`, whose `HealthProbeOptions.PublishedPort` gives another published port.
- **Upgrading** A published service's health port moves from the one Aspire picked to 8081; give
  `HealthProbeOptions.PublishedPort` if a service already listens there. An app host that fixed the port, marked
  only its other endpoints external or added the Compose healthcheck itself can drop that code.

## 0.2.0 (2026-12-08)

- **Added** `PublishBehindContainerAppsIngress()`, for a service published to Azure Container Apps: it sets
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED` and `ForwardedHeaders__TrustAnyProxy`, so the service takes the visitor's address
  and scheme from the environment's ingress and `Meadowlark.Foundation.Web` starts. It applies only when the service is
  published to a Container Apps environment, the one it is bound to or the app host's only compute environment; run, or
  published to Docker Compose or Kubernetes, it changes nothing. `PublishBehindContainerAppsIngress(ingressNetwork)`
  trusts only that network instead, as `ForwardedHeaders__KnownNetworks__0`, for an environment where something besides
  the ingress can reach the container. Aspire sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED` on each published project with
  an endpoint, so a published web host that lists no proxy stops as it starts.
- **Added** `ProjectHost.BuildAsync(resource, entryPoint, options, cancellationToken)`, in
  `Meadowlark.Foundation.AppHost.Testing`, for a service's tests: it reads the environment the app host's model gives a
  resource, as published by default, and runs the host's entry point with it until it has built its host, so a key the
  app host gives and the host does not read, which `AddSettings` refuses, fails the test instead of the deploy. The host
  is never run, even when it is built after the test gave up on it. `ProjectHostOptions` reads the environment as run
  instead, and gives values in place of the app host's expressions.

## 0.1.0 (2026-12-07)

- **Added** `builder.AddServiceDatabase(name, migrations)`, for an Aspire app host: a Postgres container with its data
  in a volume, its database, a generated secret for the application role's password, kept in the app host's user
  secrets, and the migration job, which waits for the database, migrates it as the administrator and keeps the role in
  step. It returns a `ServiceDatabase`, whose `Server`, `Database` and `Migrations` builders change what it made, and
  `ServiceDatabaseOptions` names another role or leaves out the volume.
- **Added** `WithServiceDatabase(database)`, which gives a service the application role's connection string, never the
  administrator's, and starts it once the database is up and the migration job has finished.
- **Added** `WithHealthProbes()`, which gives a .NET project a `health` endpoint on the port `Health__Port` names, kept
  out of its other endpoints, and probes `/health/live` and `/health/ready` there, as
  `Meadowlark.Foundation.ServiceDefaults` answers them.
