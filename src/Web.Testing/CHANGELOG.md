# Meadowlark.Foundation.Web.Testing changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.8.0 (2026-12-09)

- **Added** `LoopbackSite`, and so `ApiSite`, sets `AllowedHosts` to `127.0.0.1;localhost`, the names their clients
  reach them by, unless their `Settings` set it, as `Meadowlark.Foundation.Web` 0.10.0 refuses to start outside
  Development without it.
- **Changed** Requires `Meadowlark.Foundation.Web` 0.10.0, whose client pages answer a path under `/health` 404.
- **Upgrading** A test that sends a request naming another host, in its `Host` header, adds that name to
  `AllowedHosts` in its `Settings`, or is answered 400. Follow the Upgrading entries of `Meadowlark.Foundation.Web`
  0.10.0 too.

## 0.7.0 (2026-12-08)

- **Added** `LoopbackCookies`, a handler that keeps the cookies a site sets, Secure ones included, over a test's plain
  HTTP to a loopback address, as a browser does on `localhost`, and follows no redirects; it keeps and sends cookies
  only for a loopback address, and forgets one whose `Expires` is past; `ClientKeepingCookies()`, on
  `LoopbackSite` and `ApiSite`, gives a client with one, which the site disposes.
- **Added** `KeptOpenApiDocument.AssertServedAsync(client, keptPath, cancellationToken)` checks that the OpenAPI document
  an API serves is the one kept in the repository, and when it is not, writes it there and throws
  `OpenApiDocumentChangedException`, so the change fails once and shows in review; `AssertMadeAsync(services, ...)`
  does the same with the document made from an app that is built but not started.
- **Changed** An `ApiSite` takes `ApiSiteOptions.Prefix` as the API's prefix in `UseWebDefaults`, as a service does, so
  its answers carry `SecurityHeaders.ApiPolicy` and `Cache-Control: private, no-store`.
- **Changed** Requires `Meadowlark.Foundation.Web` 0.9.0.
- **Upgrading** A test that expected an `ApiSite`'s answers to carry `SecurityHeaders.SameOriginPolicy` expects
  `SecurityHeaders.ApiPolicy`. Follow the Upgrading entries of `Meadowlark.Foundation.Web` 0.9.0, which this version
  brings with it.

## 0.6.0 (2026-12-08)

- **Changed** Requires `Meadowlark.Foundation.Web` 0.8.0, which answers 503 when a person's roles cannot be found out,
  asks for them only for an endpoint that needs someone signed in, and references `Microsoft.AspNetCore.OpenApi`.
- **Upgrading** Follow the Upgrading entries of `Meadowlark.Foundation.Web` 0.8.0, which this version brings with it.

## 0.5.3 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Web` 0.7.1, which keeps Astro's hashed `_astro` files for a year.

## 0.5.2 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Web` 0.7.0, which serves static sites and keeps and shares answers when
  asked.

## 0.5.1 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Web` 0.6.0, which refuses a request body that leaves out a constructor
  parameter.

## 0.5.0 (2026-12-07)

- **Changed** An `ApiSite` refuses a request that breaks its type's data annotations, as `MapApi` does.
- **Added** `ApiSite.ClientSignedInAs(key, name, roles)` gives the test person `Role` claims, for an endpoint that
  requires a role. Code compiled against 0.4 is rebuilt, as the method gained a parameter.
- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.4.0, through `Meadowlark.Foundation.Web`.
- **Changed** Depends on `Meadowlark.Foundation.Web` 0.5.0.

## 0.4.0 (2026-12-07)

- **Changed** Depends on `Meadowlark.Foundation.Web` 0.4.0, so an `ApiSite` compresses the client's pages as the
  service does.

## 0.3.0 (2026-12-07)

- **Added** `ApiSite`, a loopback site that runs a service's endpoints behind `UseWebDefaults`, as the service does,
  with a test sign-in in place of the session cookie: `site.ClientSignedInAs(key, name)` sends requests as that person,
  and `site.Client` as no one. A slice's endpoint tests no longer build a pipeline of their own, which lacked the
  cross-site guard, the security headers and the rate limits.
- **Changed** The package depends on `Meadowlark.Foundation.Web` 0.3.0, whose defaults an `ApiSite` runs.

## 0.2.0 (2026-12-07)

- **Changed** A site checks every registration when it is built, and refuses a scoped service resolved from the root,
  in every environment, not only in `Development`. A service that cannot be built now fails the site's constructor
  with an `AggregateException` naming it, on every machine.
- **Upgrading** Fix each registration the check reports, such as a service whose dependency the test never
  registered. Drop your own `UseDefaultServiceProvider` call that turns on `ValidateOnBuild` and `ValidateScopes` in
  `Register`, if you had one; a call there still replaces the site's options, for a test that must turn them off.

## 0.1.0

The changes up to this version are in the repository's commit history.
