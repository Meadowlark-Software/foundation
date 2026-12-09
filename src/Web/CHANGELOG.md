# Meadowlark.Foundation.Web changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.10.0 (2026-12-09)

- **Added** Signing out ends every session of the person signed in before it, in any browser and on every instance
  that shares the app's `IDistributedCache`, not only the browser's own: the time is recorded for `SignIn:MaxAge` and
  a session signed in before it is refused from its next request. `IPersonSignOuts.SignOutEverywhereAsync(person)`,
  which `AddCookieSignIn` registers, does the same for someone else, such as a person an administrator bars. With no
  cache registered, `AddCookieSignIn` keeps the record in the process, and logs a warning as the app starts outside
  Development. With the cache out of reach, a session stands by its age alone and signing out still clears the
  browser's cookie, each logged; a call to the cache is given up after a second, and after a read fails the cache is
  not read for ten seconds. `SignOutEverywhereAsync` throws the cache's exception, or a `TimeoutException`.
- **Changed** `AddWebDefaults` stops Kestrel sending a `Server` header, and limits a request body to
  `Kestrel:Limits:MaxRequestBodySize`, or `WebDefaults.MaxRequestBodyBytes`, a megabyte unless set, where Kestrel
  allowed about 28 MB; a larger body is answered 413, and a limit below 1 byte stops the start. The limit wins over a
  `ConfigureKestrel` registered before `AddWebDefaults`.
- **Changed** Outside Development, `AddWebDefaults` refuses to start, with an `OptionsValidationException` naming
  `AllowedHosts`, when that setting is `*`, `0.0.0.0`, `[::]` or not set, so a deployed service answers 400 to a request for a host that is
  not its own. The build that writes the OpenAPI document is not checked.
- **Upgrading** Set `AllowedHosts` in each deployed environment to the host names the service is reached by, separated
  by `;`, such as `"AllowedHosts": "app.example.com"`, and remove `"AllowedHosts": "*"` from `appsettings.json`, or move
  it to `appsettings.Development.json`. A test that starts the app outside Development sets it too; `ApiSite` and
  `LoopbackSite` in `Meadowlark.Foundation.Web.Testing` 0.8.0 set it to their loopback names, so a test that sends
  another `Host` adds that name.
- **Upgrading** An endpoint that reads a body larger than a megabyte, such as an upload, takes
  `[RequestSizeLimit(bytes)]`, or `.WithMetadata(new RequestSizeLimitAttribute(bytes))`, or the service sets
  `Kestrel:Limits:MaxRequestBodySize`. A service that set `Limits.MaxRequestBodySize` in its own `ConfigureKestrel`
  moves it to that key or to `WebDefaults.MaxRequestBodyBytes`.
- **Upgrading** A service run as more than one instance registers an `IDistributedCache` they share, such as Redis's
  with `AddStackExchangeRedisCache`, so a sign-out reaches every instance. A service that kept its own record of
  sign-outs, refusing a session signed in before one in `OnValidatePrincipal` and recording one in `OnSigningOut`,
  removes it, and calls `IPersonSignOuts` where it signed a person out itself; the package's record starts empty, so a
  session signed in before a sign-out the service recorded stands until `SignIn:MaxAge`.
- **Changed** `MapClientPages`, and so `MapApi`, answers a path under `/health` 404 rather than with a page, as it
  does a path under the API's prefix: the service defaults answer their probes there on a port of their own, so a
  probe pointed at the service's port now fails rather than passing on the client's page.
- **Upgrading** A client with a page of its own under `/health` moves it to another path.

## 0.9.0 (2026-12-08)

- **Added** `ServiceUnavailableException`, thrown where what an answer needs cannot be had for now, such as when a
  worker does not answer: the request is answered 503 as a problem with the code `serviceUnavailable`, or the
  exception's `Code`, with `Retry-After` and `retryAfterSeconds` when its `RetryAfter` is set, and a warning is logged.
  `WebDefaults.ServiceUnavailableExceptions` lists other exception types answered the same way, such as
  `typeof(TimeoutException)` for a message bus whose requests throw it. `PersonRolesUnavailableException` is answered by
  the same handler, as before.
- **Added** `[SessionSignIn("api/session", Documented = true)]` keeps a sign-in controller's actions in the API
  explorer and the OpenAPI document, for a client that calls the sign-in through the document's types.
- **Added** `options.FitForGeneratedClients(title)`, on `AddOpenApi`'s options, fits the document for a client whose
  types are generated from it: a number is a number, not a number or a string, each property whose C# type cannot be
  null is required unless the JSON options may leave it out when writing, the title is the one given, and no servers
  are listed.
- **Changed** An answer under `WebPipeline.ApiPrefix`, or the `apiPrefix` of `UseSecurityHeaders`, that says nothing of
  caching gets `Cache-Control: private, no-store`, so neither the browser nor a proxy keeps a person's data. An endpoint
  that `CacheAnswers` keeps its `public, max-age` for a 200 to someone not signed in, and one that sets
  `Cache-Control` itself keeps what it set.
- **Fixed** `CacheAnswers` on a controller's actions, such as `app.MapControllers().CacheAnswers(duration)`, no longer
  marks an answer that is not a 200, such as `NotFound()`, as one the browser may keep: a controller's result is read
  for its status as a minimal endpoint's is.
- **Fixed** `CacheAnswers` tells the browser it may keep a minimal endpoint's file, such as `TypedResults.File(...)`, as
  the server already kept it; a result that says no status counts as a 200, and an answer that starts with another
  status, such as a redirect, has the header taken back.
- **Fixed** `CacheAnswers` no longer writes its `Cache-Control` over one the endpoint set itself.
- **Changed** A `PersonRolesUnavailableException` is now logged as a warning, with the request's method and path, as a
  `ServiceUnavailableException` is; ASP.NET logged nothing for it once answered.
- **Upgrading** An API answer that should be kept by the browser or a proxy, and is not from an endpoint that
  `CacheAnswers`, sets `Cache-Control` itself; one that marked its answers `private, no-store` itself, such as with an
  attribute of its own, may stop. A test that expected no `Cache-Control` on an API answer expects
  `private, no-store`.
- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.4.1, which adds `AddLocalSettings`.

## 0.8.0 (2026-12-08)

- **Added** `PersonRolesUnavailableException`, which an `IPersonRoles` throws when it cannot find out a person's roles
  for now, such as when the worker that owns them does not answer. Every request to an endpoint that needs someone
  signed in, the session's GET included, is then answered 503 as a problem with the code `rolesUnavailable`, and
  `Retry-After` when the exception's `RetryAfter` is set, before authorization decides, so no check runs without the
  roles.
- **Added** `WebPipeline.CompressApi`, with `ApiPrefix`, compresses the API's JSON and problem answers with Brotli or
  gzip at the fastest level, outside the output cache, for an API none of whose answers holds a secret beside what a
  request put in it; `UseApiCompression(apiPrefix)` is the step, for a pipeline of the service's own, which stops the
  start when it comes after `UseRouting`. An endpoint opts out with `IHttpsCompressionFeature`.
- **Added** `options.AddTooManyRequestsDocumentation()`, on `AddOpenApi`'s options, says on each operation that
  declares a 429 that it carries `Retry-After`, and a problem when the operation did not say what it carries, under
  the schema id the document's `CreateSchemaReferenceId` gives.
- **Added** `[SessionSignIn("api/session")]` puts an MVC controller that signs people in under the session, as an
  `ISessionSignIn` does minimal endpoints: each action answers under the session's path, to anyone, limited by
  `RateLimits.SignIn`, unless it carries `[Authorize]`, its own or its controller's, or an absolute route; the actions
  are left out of the OpenAPI document.
- **Changed** Depends on `Microsoft.AspNetCore.OpenApi` 11.0.0, which every service with an OpenAPI document references
  already.
- **Changed** `AddPersonRoles` asks `IPersonRoles` only for a request routed to an endpoint that does not allow
  anonymous requests, so a client page, a sign-in or a 404 never waits on it.
- **Upgrading** An endpoint that allows anonymous requests no longer sees the roles `AddPersonRoles` gives: a signed-in
  person's `User.IsInRole` is false there for those roles. Give such an endpoint a policy, or read the roles some
  other way.
- **Upgrading** The roles `AddPersonRoles` gives are read in authentication only once routing has chosen an endpoint.
  A pipeline of its own that calls `UseAuthentication` before `UseRouting` moves it after, and middleware or an
  `app.Map` or `UseWhen` branch that reads `User.IsInRole` outside an endpoint reads the roles some other way.
- **Upgrading** A service that gave a person a role of its own to mean that their roles are unknown, and answered it
  with an `IAuthorizationMiddlewareResultHandler` of its own, throws `PersonRolesUnavailableException` from its
  `IPersonRoles` instead and removes the role and the handler.
- **Upgrading** A consumer now takes `Microsoft.AspNetCore.OpenApi` 11.0.0, and through it `Microsoft.OpenApi` 3.11 or
  later: one that pins an older version of either raises it.

## 0.7.1 (2026-12-08)

- **Fixed** A file Astro names by its content in its `_astro` folder, such as `_astro/index.DiD7r5gU.js`, is kept for a
  year, as `main-RWNBKTSF.js` is, so a static site need not rename Astro's output. A dot before the hash counts only
  there, since elsewhere a name such as `vendor.licenses.js` can be an ordinary one.

## 0.7.0 (2026-12-08)

- **Added** `MapClientPages(apiPrefix, layout)` serves a static site's build: `ClientPageLayout.FilePerPage` answers
  `/guides/setup` with `guides/setup.html`, as Astro's `build.format: 'file'` writes it, and
  `ClientPageLayout.FolderPerPage` with `guides/setup/index.html`; any other path is answered 404 with the site's
  `404.html`.
- **Added** `SecurityHeaders.StaticSitePolicy`, for a site whose pages carry their own script policy in a `<meta>`, and
  `SecurityHeaders.ApiPolicy`; `WebPipeline.ApiPrefix` and `ApiContentSecurityPolicy`, and
  `UseSecurityHeaders(policy, apiPrefix, apiPolicy)`, give the API's answers a policy of their own.
- **Added** `.CacheAnswers(duration)` keeps an endpoint's successful answers on the server and tells the browser it
  may keep them as long, within `OutputCache:SizeLimitMegabytes`; `.AllowCrossOrigin()` lets the sites in
  `Cors:AllowedOrigins` read an endpoint's answers with GET and HEAD, each with a kept answer of its own.
- **Changed** `UseWebDefaults` adds `UseCors` after `UseRouting` and `UseOutputCache` last, and `AddWebDefaults`
  registers CORS and the output cache, and stops the start for a key in the `Cors` or `OutputCache` section it does
  not read.
- **Removed** `AddOpenIdSignIn` and `OpenIdSignInSettings`, and the dependency on
  `Microsoft.AspNetCore.Authentication.OpenIdConnect`, are in the new `Meadowlark.Foundation.Web.SignIn` package.
- **Added** `ISessionSignIn`, a way of signing people in that maps its own endpoints under the session, which
  `MapSession` asks each one registered to do.
- **Upgrading** A service that calls `AddOpenIdSignIn` adds `Meadowlark.Foundation.Web.SignIn` and
  `using Meadowlark.Foundation.Web.SignIn.DependencyInjection;`, and `using Meadowlark.Foundation.Web.SignIn;` where it
  names `OpenIdSignInSettings`. The log category of a failed sign-in is now
  `Meadowlark.Foundation.Web.SignIn.OpenIdSignIn`.
- **Upgrading** Remove a `UseCors` or `UseOutputCache` that follows `UseWebDefaults`, and move a setting of the
  service's own out of a `Cors` or `OutputCache` section, or replace it with `Cors:AllowedOrigins`,
  `OutputCache:SizeLimitMegabytes`, `.AllowCrossOrigin()` and `.CacheAnswers(duration)`.

## 0.6.0 (2026-12-08)

- **Changed** `AddWebDefaults` sets `RespectRequiredConstructorParameters` on the JSON options that minimal APIs read
  request bodies with, so a body that leaves out a constructor parameter, such as a field of a positional record, is
  answered 400, where before it was filled with the type's default.
- **Upgrading** Give a default value in the constructor to each parameter of a request record that a client may leave
  out, such as `int Page = 1`, or make it an `init` property.

## 0.5.0 (2026-12-07)

- **Added** `MapJobBoard(pattern, roles)` maps a GET that answers what each scheduled job of the process did last,
  from `IJobBoard`, to a person with one of the roles only, with the last pass's time in milliseconds.
- **Added** Metrics on the `Meadowlark.Foundation.Web` meter: `meadowlark.web.refusals`, each request refused as
  cross-site or from an unlisted proxy, tagged by `reason`.
- **Added** Every endpoint on `MapApi`'s group refuses a request whose arguments break their types' data annotations
  or `IValidatableObject` checks, before it runs, as `Problems.Invalid` does, with a code for each rule, such as
  `required` or `tooLong`, under each field's JSON path; `.ValidateRequests()` does the same for another group.
- **Upgrading** An endpoint under `MapApi` whose request type already carries data annotations now answers 400 for a
  request that breaks them, instead of running; remove an annotation the endpoint means to accept.
- **Added** Roles. `builder.AddPersonRoles<TRoles>()` gives each request's person the roles the service's own
  `IPersonRoles` says they have; `SignIn:OpenId:RoleClaim` keeps a provider's roles in the session; and
  `.RequireRole("admin")` on an endpoint or group answers anyone else signed in 403. The session endpoint answers the
  roles as `{ "name": ..., "roles": [...] }`, and the development sign-in by name answers them too.
- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.4.0, and counts a signed-in person's requests under
  `PersonKey()`, the same rule as before.
- **Added** `WebDefaults.OwnRateLimitSettings`, the type a service binds its own settings in the `RateLimits` section
  to. With `OwnRateLimits` set, a key in that section that is neither its property nor the package's setting stops the
  start, naming it, as without `OwnRateLimits`; left null, the section is not checked, as in 0.4.0.

## 0.4.0 (2026-12-07)

- **Added** `WebDefaults.OwnRateLimits`, a service's own rate limits, applied after the package's, so what it sets,
  such as its own `GlobalLimiter` or `OnRejected`, wins. `RateLimits.SignIn`, `RateLimits.Costly` and the limit on the
  client's files stay. Before, a service replaced the package's limiter only by calling `AddRateLimiter` after
  `AddWebDefaults`, which worked because of the order of the calls.
- **Changed** `AddWebDefaults` stops the start when the `ForwardedHeaders`, `Hsts` or `RateLimits` section holds a key
  that is none of the package's settings, naming it. Binding ignored it, so a misspelled limit changed nothing. The
  `RateLimits` section may hold any key when `OwnRateLimits` is set.
- **Upgrading** A service whose `ForwardedHeaders`, `Hsts` or `RateLimits` section holds other keys corrects or
  removes them; the error names each. One that keeps its own rate limits in the `RateLimits` section and applies them
  with `AddRateLimiter` after `AddWebDefaults` moves that call into
  `AddWebDefaults(web => web with { OwnRateLimits = options => ... })`.

- **Fixed** The page `MapClientPages` answers with, for a reload or a bookmark of one of the client's paths, is
  compressed again when the browser accepts it. 0.3.0 compressed only what `UseClientFiles` served, so the page went
  out whole. It is a file from `wwwroot` and holds nothing from the request; the API's answers stay uncompressed.

## 0.3.0 (2026-12-07)

- **Added** `builder.AddOpenIdSignIn()`, which signs people in through the OpenID Connect provider the `SignIn:OpenId`
  section names (`Authority`, `ClientId`, `ClientSecret`), by the authorization code flow with PKCE, into the session
  `AddCookieSignIn` keeps, with the provider's `sub` as the person's key. `MapApi` and `MapSession` map
  `<session>/sign-in?returnUrl=/a/place`, which sends the browser to the provider and back to that place on this site,
  and refuses a place on another site. In development with no provider, `<session>/development` signs in the name it
  is given instead, only to a request from this machine, with a warning in the log; outside development with none,
  the app refuses to start. A new service
  had no way to sign anyone in, so every call its client made was answered 401. `AddOpenIdSignIn(configure,
  configureOpenId)` changes the settings in code and adds scopes and events; a change to the flow's essentials stops
  the start. The package now depends on `Microsoft.AspNetCore.Authentication.OpenIdConnect` and
  `Meadowlark.Foundation.Hosting`.
- **Added** `app.MapApi("api")`, which maps the group the API's endpoints go on and returns it, the session under it
  at `api/session`, and the client's pages for every path outside it. A service wrote its prefix three times, for
  `MapGroup`, `MapSession` and `MapClientPages`, and a page answered an API route if one of them differed.
  `MapSession` and `MapClientPages` stay public for a service that needs them apart.
- **Changed** The app refuses to start, naming each change, when a service changed the session cookie's name, path,
  domain, `SecurePolicy`, `HttpOnly` or `SameSite`, with `AddCookieSignIn(configure)` or `Configure` on the cookie's
  options. Before, the change went through, and the cookie lost what its `__Host-` name promises, or was dropped by the
  browser and ended every session.
- **Upgrading** A service that changed any of those cookie options drops the change; set only the cookie's events in
  `AddCookieSignIn(configure)`.
- **Added** `app.UseWebDefaults()`, which takes every step of the pipeline in the order they need, with authentication
  and authorization only when they are registered, and `WebPipeline`, for a service's own content security policy or
  an API that serves no client files. A service had to call nine steps itself, in an order only the README gave. The
  steps stay public for a service that needs its own order.
- **Added** `AddWebDefaults(configure)` and `AddCookieSignIn(configure)`, which let the composition root change in code
  the settings read from the `ForwardedHeaders`, `Hsts`, `RateLimits` and `SignIn` sections, as the records
  `WebDefaults`, `ForwardedHeadersSettings`, `HstsSettings`, `RateLimitSettings` and `SignInSettings`. A value set in
  code wins over configuration, and the result is checked as configuration alone is. Before, they were read once from
  configuration, and nothing else could change them. `AddCookieSignIn(configure, configureCookie)` sets the settings and
  the session cookie's options together.
- **Changed** Outside development, a request whose `X-Forwarded-Proto` came from a proxy not listed in
  `ForwardedHeaders:KnownProxies` or `KnownNetworks` is answered 400 with a problem, and the proxy's address is logged
  once as an error. It was answered as if it came from the proxy over plain HTTP, with only a warning.
- **Upgrading** A service behind a proxy lists it in `ForwardedHeaders:KnownProxies` or `KnownNetworks`, or, where
  only the platform's ingress can reach it, sets `ForwardedHeaders:TrustAnyProxy=true` with
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, before taking this version. A warning naming the proxy in its log says it needs
  to.
- **Changed** The cross-site guard logs a refusal at most once a minute, with a count of those not logged since, and
  cuts the path past 200 characters and `Sec-Fetch-Site` past 32. It logged every refusal in full, so a page that sent
  many could fill the log.
- **Changed** `UseClientFiles` compresses only the client's files in `wwwroot`. It compressed every answer after it of a
  compressed type, so an endpoint's `text/html` answer that held a secret beside what the request put in it could give
  the secret away (BREACH). The pages, such as `index.html`, are no longer compressed either.

## 0.2.0 (2026-12-07)

- **Added** `RateLimits.Costly`, a policy for endpoints that cost much more than a read: `RateLimits:CostlyPermitsPerMinute`
  requests a minute from each person or address, 30 unless set.
- **Added** A cap on how many of one person's, or address's, requests are under way at once: `RateLimits:RequestsAtOnce`
  (8 unless set), with `RateLimits:RequestsWaiting` more waiting for a place (32 unless set).
- **Added** A limit on the client's files, counted by address: `RateLimits:FilePermitsPerMinute` a minute, 300 unless
  set. They were not counted before.
- **Added** A 429 is a problem whose `retryAfterSeconds` (`Problems.RetryAfterSecondsMember`) says how many seconds to
  wait, as `Retry-After` does.
- **Upgrading** A service that answered more than 8 requests at once from one person, or 300 of the client's files a
  minute from one address, raises `RateLimits:RequestsAtOnce` or `RateLimits:FilePermitsPerMinute`. One that replaced
  the package's limits for these can drop its own and use the settings and `RateLimits.Costly`.
- **Fixed** An error answered by an `IExceptionHandler` of the service's own with only a status, such as a 503, is
  given a problem body, as the README says, instead of going out empty. `UseProblemAnswers` now runs the status code
  pages outside the exception handler.
- **Upgrading** A service that ran `UseStatusCodePages` outside `UseProblemAnswers` itself, to get those bodies, can
  drop it.

- **Added** The app refuses to start, naming the step and where it goes, when `UseClientFiles` has no explicit
  `UseRouting` after it, or `UseRateLimits` is not after `UseRouting` and `UseAuthentication` and before
  `UseAuthorization`. Out of order, the client's files were answered with `index.html`, endpoint limits were skipped, or
  people were counted by address. A step without `AddWebDefaults`, or `MapSession` without `AddCookieSignIn`, now says
  which call is missing, instead of naming an internal type.
- **Upgrading** A pipeline with these steps out of order now fails to start: put them in the README's order. With
  sign-in, call `UseAuthentication` yourself before `UseRateLimits`, rather than leaving it to the `WebApplication`.
- **Added** `AddCookieSignIn(configure)`, to set the session cookie's options, such as an `OnValidatePrincipal` that
  checks a person may still sign in.
- **Fixed** Cookie events a service sets run with the package's, whether it sets them before or after
  `AddCookieSignIn`. Before, one set first was dropped, and one set after replaced the package's, so a session outlived
  its age limit. `EventsType`, whose events would skip that limit, is refused.

## 0.1.0

The changes up to this version are in the repository's commit history.
