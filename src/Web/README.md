# Meadowlark.Foundation.Web

Secure ASP.NET Core defaults for a web API that serves its own client, from forwarded headers to sessions, rate limits,
and the client's pages.

The pipeline steps are in `Meadowlark.Foundation.Web`, the session types in `Meadowlark.Foundation.Web.Sessions`, and
registration in `Meadowlark.Foundation.Web.DependencyInjection`.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddWebDefaults();
builder.AddOpenIdSignIn(); // from Meadowlark.Foundation.Web.SignIn
var app = builder.Build();

app.UseWebDefaults();
var api = app.MapApi();
// map the API's endpoints on api
```

`MapApi()`, after `UseWebDefaults`, maps a route group for the API under the pipeline's `ApiPrefix` (`api` by default),
the session at `api/session` when sign-in is registered, and the client's pages for every other path. A `WebPipeline`
changes the defaults, such as `ApiPrefix = "v1"`, `ClientPages = ClientPageLayout.FilePerPage` for a static site, a
different content security policy, or `ServesClientFiles = false` for an API without a client:

```csharp
app.UseWebDefaults(new WebPipeline { ContentSecurityPolicy = policy, ServesClientFiles = false });
```

`UseWebDefaults` adds every step below in order, with authentication and authorization only when they are registered.
A service that needs its own step between them, or a different order, adds the steps itself, in this order:

```csharp
app.UseTransportSecurity();
app.UseSecurityHeaders(SecurityHeaders.SameOriginPolicy);
app.UseProblemAnswers();
app.UseCrossSiteProtection();
app.UseClientFiles();
app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseRateLimits();
app.UseAuthorization();
app.UseOutputCache();
```

The app fails to start, with a message naming the step and where it goes, when:

- `UseClientFiles` is not followed by an explicit `UseRouting`;
- `UseRateLimits` is not after `UseRouting` and, with sign-in, `UseAuthentication`, or is not before `UseAuthorization`;
- a step runs without `AddWebDefaults`, or `AddWebDefaults` is called without any step, such as when `UseWebDefaults`
  was forgotten;
- `MapSession` runs without `AddOpenIdSignIn` or `AddCookieSignIn`;
- outside Development, `AddOpenIdSignIn` has no `SignIn:OpenId:Authority` and `SignIn:OpenId:ClientId`;
- outside Development, `AllowedHosts` is `*` or not set;
- outside Development, with sign-in, no data protection key repository is configured.

## Configuration

`AddWebDefaults` binds the `ForwardedHeaders`, `Hsts`, `RateLimits`, `Cors`, and `OutputCache` sections and
`Kestrel:Limits:MaxRequestBodySize` to a `WebDefaults`, and `AddCookieSignIn` binds the `SignIn` section to a
`SignInSettings`. Each is a record that code can change with `with`:

```csharp
builder.AddWebDefaults(web => web with
{
    Hsts = web.Hsts with { IncludeSubDomains = true },
    RateLimits = web.RateLimits with { PermitsPerMinute = 600 },
});
builder.AddCookieSignIn(signIn => signIn with { IdleTimeout = TimeSpan.FromMinutes(20) });
```

A value set in code overrides configuration; a value not set keeps the configured one, so settings that differ between
environments stay in configuration. The result is validated as configuration is. A key in any of these sections that
the package does not read, such as a misspelled one, stops the app from starting. The sections are checked as
`AddSettings` in Meadowlark.Foundation.Hosting checks a service's own, and one message names every mistake by its
configuration key.

## Forwarded headers

Only listed proxies may forward a request's scheme and client address: `ForwardedHeaders:KnownProxies`,
`KnownNetworks` (such as `ForwardedHeaders__KnownNetworks__0=10.0.0.0/8`), and `ForwardLimit`, the number of proxies in
front of the API. An invalid entry stops the app from starting.

Outside Development, a request whose scheme an unlisted proxy forwarded is answered 400, and the proxy's address is
logged once as an error; in Development its headers are ignored and the address is logged once as a warning. A
forwarded address alone is not refused, since a proxy in front of the browser may add it.

When `ASPNETCORE_FORWARDEDHEADERS_ENABLED` is set, ASP.NET reads the headers itself, no longer trusts the local machine,
and with no proxy listed trusts every sender. The app then fails to start unless a proxy is listed or
`ForwardedHeaders:TrustAnyProxy=true`. Set that only where nothing but the platform's ingress can reach the API, as on
Azure Container Apps, whose ingress has no fixed address.

## Allowed hosts and request size

Outside Development, `AllowedHosts` must list the hosts the service is reached by, separated by `;`, such as
`app.example.com;www.example.com`, or `*.example.com` for subdomains. The app fails to start when it is `*`, `0.0.0.0`,
`[::]`, or not set, and a request for any other host is answered 400. Development and the OpenAPI document build accept
any host unless it is set.

Kestrel sends no `Server` header and reads no request body larger than `Kestrel:Limits:MaxRequestBodySize`, in bytes,
or `WebDefaults.MaxRequestBodyBytes` in code (one megabyte by default); a larger body is answered 413. An endpoint that
accepts more, such as an upload, uses `[RequestSizeLimit(bytes)]` on a controller action or
`.WithMetadata(new RequestSizeLimitAttribute(bytes))` on a minimal endpoint. The limit is Kestrel's, not IIS's or
HTTP.sys's, and it overrides a `ConfigureKestrel` registered before `AddWebDefaults`, so set it by the key or in
`WebDefaults`.

## HTTPS

Outside Development, browsers are told to use only HTTPS for a year, and every cookie is Secure.
`Hsts:IncludeSubDomains=true` covers subdomains too; set it only on a domain you control.

## Cross-site requests

An unsafe request is refused with 403 when the browser's `Sec-Fetch-Site` says it came from anywhere but the site's own
pages, which SameSite cookies alone do not stop for a sibling subdomain. A refusal is logged as a warning at most once a
minute, with a count of those not logged.

The `Meadowlark.Foundation.Web` meter counts these refusals and the unlisted proxy's in `meadowlark.web.refusals`,
tagged by `reason`: `crossSite` or `unlistedProxy`.

## Security headers

Every response, errors included, carries the content security policy and headers that forbid MIME sniffing, framing,
and device access. An endpoint that sets one of these headers itself, such as `Referrer-Policy: no-referrer`, keeps its
own value.

- `SecurityHeaders.SameOriginPolicy`, the default, allows only the site itself.
- `SecurityHeaders.StaticSitePolicy` is for a static site whose build writes each page's policy into a `<meta>`, as
  Astro's `security.csp` does. It adds only what a `<meta>` cannot carry: no framing, plugins, or base URL or forms
  elsewhere.
- `SecurityHeaders.ApiPolicy`, the default for responses under `ApiPrefix`, lets nothing load from them.

```csharp
app.UseWebDefaults(new WebPipeline { ContentSecurityPolicy = SecurityHeaders.StaticSitePolicy });
```

## Problem details

Every error is written as `application/problem+json`, with the request's `traceId`. An uncaught exception is logged and
answered 500, or with a bad request's own status, without its message. An error status with no body, such as a 404, the
cross-site guard's 403, or a status set by a service's own `IExceptionHandler`, gets one.

An expected failure is a value, not an exception. Return `Problems.Failed(409, "orderShipped")`, or
`Problems.Invalid(("email", "taken"), ("items[0].name", "required"))` for invalid fields. Both use codes, not sentences,
for the client to word. A field is named by its JSON path; a C# path, such as `Items[0].Name` from a validator, is
renamed to match.

## Request validation

Every endpoint on `MapApi`'s group validates its arguments against their data annotations, at any depth, and their
`IValidatableObject`, and answers an invalid request as `Problems.Invalid` does, without running the endpoint. Each
broken rule is a code: `required`, `tooLong`, `tooShort`, `outOfRange`, `notEmail`, `notUrl`, `notPhone`,
`notMatching`, `notAllowed`, or `notSame`; or the rule's `ErrorMessage` when it is a code, such as
`[MinLength(10, ErrorMessage = "needsTenLetters")]`; otherwise the rule's name. A missing required value is only
`required`. An endpoint whose arguments have no rules costs nothing.

A route group mapped another way adds `.ValidateRequests()`. Rules that span requests or need stored data stay in the
service, which returns `Problems.Invalid` itself.

## JSON

A request body read through a constructor, such as a positional record's, must include every constructor parameter; a
missing one is answered 400 rather than filled with its type's default. A property that may be omitted has a default
value in the constructor, or is an `init` property.

A JSON number is read only from a number, not a string, so the OpenAPI document and generated clients type it as a
number. Enums are written and read by name, such as `"Pending"`, with no `[JsonConverter]`; for `"pending"`, set
`web with { EnumNaming = JsonNamingPolicy.CamelCase }`. These rules apply to minimal endpoints and controllers, but not
to JSON the service writes elsewhere, such as to a message bus.

## Sessions

`AddCookieSignIn` keeps a session in a `__Host-session` cookie that is host-only, Secure, SameSite=Strict, and HttpOnly.
A session ends after `SignIn:IdleTimeout` unused (one hour by default), each use after halfway renewing it, and
`SignIn:MaxAge` after sign-in (12 hours by default). Every endpoint requires a signed-in person unless it allows
anonymous requests (`csharp 26`); the client's pages do. A request with no session is answered 401, and a forbidden one
403, never a redirect.

`MapApi()` maps `api/session`: GET returns `{ "name": ..., "roles": [...] }`, and DELETE ends the session.
`builder.AddSessionDetails<PersonDetails>()` adds `"details"` from the service's `ISessionDetails`, such as its own id
for the person; a `ServiceUnavailableException` from it is answered 503.

Signing out clears the cookie and records the time in the app's `IDistributedCache`, so every earlier session of the
person, in any browser, is refused on every instance that shares the cache; their next sign-in is valid.
`IPersonSignOuts.SignOutEverywhereAsync(person)` does the same for another person, such as one an administrator bars.
Register the cache, such as `AddStackExchangeRedisCache`, before or after `AddCookieSignIn`; without one, sign-outs are
kept in the process, which suffices only for a single instance, and outside Development a warning is logged at startup.
Records last `SignIn:MaxAge` under the key `Meadowlark.Foundation.Web:signed-out:<person>`, so services that share a
cache need distinct instance names, such as Redis's `InstanceName`.

When the cache is unreachable, a session is checked by its age alone, and signing out still clears the cookie and
returns 204; the first is logged as a warning and the second as an error. Each cache call times out after one second,
and after a failed read the cache is skipped for ten seconds. `SignOutEverywhereAsync` instead throws the cache's
exception, or a `TimeoutException`, since its caller must know the sessions are still valid.

The session is kept only in the cookie unless the service stores it: `AddPostgresSessions` in
`Meadowlark.Foundation.Persistence.Postgres` keeps it in the database, and `IPersonSessions` ends every session of a
person. Outside Development, the service must configure where its data protection keys are kept, or a restart would
sign everyone out: `AddPostgresDataProtection`, or ASP.NET's `PersistKeysToFileSystem` on a mounted volume.

To end the session of a person who should no longer have one, such as a deleted account, register
`builder.AddPersonCheck<AccountCheck>()`. Its `IPersonCheck` is called for each request to an endpoint that needs a
person; a refused session ends and the request is answered 401. When it cannot decide, it throws a
`ServiceUnavailableException`, and the request is answered 503 with the session kept.

To handle the cookie's events, pass them to `AddCookieSignIn(options => options.Events.OnValidatePrincipal = ...)`.
`OnValidatePrincipal` runs only for a session within its age limit, and `OnSigningIn` after the package's. A change to
the cookie's name, path, domain, `SecurePolicy`, `HttpOnly`, or `SameSite` stops the app from starting, and `EventsType`
is refused. To change the timeouts too, use `AddCookieSignIn(signIn => signIn with { ... }, options => ...)`.

## Signing in

`AddOpenIdSignIn` in `Meadowlark.Foundation.Web.SignIn` signs people in through an OpenID Connect provider, or by name
in Development, and maps its endpoints under the session through `ISessionSignIn`. A service that signs people in
another way registers its own `ISessionSignIn`, or calls `HttpContext.SignInAsync` from its own endpoint. Signing in
ends any stored session the browser already had, so the new session gets a new key; the old session's person stays
signed in elsewhere.

A service that uses MVC controllers puts `[SessionSignIn("api/session")]` on its sign-in controller. Each action, such
as `[HttpPost("sign-in")]` at `api/session/sign-in`, allows anonymous requests limited by `RateLimits.SignIn`, and
`MapControllers` maps it. An action with `[Authorize]`, on itself or its controller, or an absolute route is left
unchanged. The actions are omitted from the OpenAPI document unless `Documented = true`, for a generated client that
calls the sign-in. The API group's conventions, such as `ValidateRequests`, do not apply to controllers; use
`[ApiController]`.

## Roles

`builder.AddPersonRoles<AdminTable>()` adds the roles from the service's `IPersonRoles` to each request's person,
fetched once per request from its scope, so it may read the database and a change takes effect on the next request.
The cookie never holds them. `SignIn:OpenId:RoleClaim`, such as `roles` for Microsoft Entra ID's app roles, adds the
provider's roles too.

An endpoint or group adds `.RequireRole("admin")`, or several roles, any of which grants access: another signed-in
person is answered 403, and a request with no one signed in 401. `api/session` returns the roles, sorted, so the client
can show only what the person may use.

Roles are fetched only for an endpoint that does not allow anonymous requests, during authentication after routing, so
authentication must follow `UseRouting`, and middleware outside an endpoint sees no roles. When `IPersonRoles` cannot
get them, it throws `PersonRolesUnavailableException`, with `RetryAfter` if known. Every request to an endpoint that
needs a person, the session's GET included, is then answered 503 with the code `rolesUnavailable` and `Retry-After`,
before authorization, so no check, even one that refuses a role such as `suspended`, runs without the roles. Endpoints
open to everyone still respond.

## Unavailable dependencies

An endpoint or controller that needs something temporarily unavailable, such as a worker that does not respond, throws
`ServiceUnavailableException`, with `RetryAfter` if known and `Code` to name it, such as `pricesUnavailable`. The
request is answered 503 as a problem with that code, or `serviceUnavailable`, with `Retry-After` and `retryAfterSeconds`
when a wait was given, and a warning is logged. Another library's exception, such as a message bus's `TimeoutException`,
is handled the same way when listed in `web with { ServiceUnavailableExceptions = [typeof(TimeoutException)] }`,
including derived types.

## OpenAPI

`builder.Services.AddOpenApi(options => options.AddTooManyRequestsDocumentation())` documents `Retry-After` and the
problem body on each operation that declares a 429. Declare it where rate limits apply, such as
`api.ProducesProblem(StatusCodes.Status429TooManyRequests)`; an operation that declares none is unchanged.

For a client generated from the document, which the repository keeps (`csharp 27`), add
`options.FitForGeneratedClients("Orders API")`: each property whose C# type cannot be null is required, the title is
the one given, and no servers are listed. `KeptOpenApiDocument` in `Meadowlark.Foundation.Web.Testing` checks the
served document against the kept one.

## Job board

`api.MapJobBoard("jobs", "admin")` maps a GET of `api/jobs` that returns the status of each scheduled job in the
process, from Jobs' `IJobBoard`, to a person with one of the given roles. At least one role is required, since errors
include exception messages. Durations are in `lastTookMilliseconds`; the Angular package's `JobOnBoard` is the client's
type. Each process returns its own board, so behind a load balancer it is the board of whichever process responded.

## Rate limits

Each signed-in person, or each address when no one is signed in, may make `RateLimits:PermitsPerMinute` requests per
minute (300 by default), with `RateLimits:RequestsAtOnce` concurrent (8 by default) and `RateLimits:RequestsWaiting`
more queued, oldest first (32 by default). Past that, requests are answered 429 with `Retry-After` and a problem whose
`retryAfterSeconds` says the same; the concurrency limit gives no wait.

- `.RequireRateLimiting(RateLimits.SignIn)` on an endpoint that signs people in or checks a code or password allows each
  address `RateLimits:SignInPermitsPerMinute` (10 by default).
- `.RequireRateLimiting(RateLimits.Costly)` on an endpoint that costs much more than a read allows each person or
  address `RateLimits:CostlyPermitsPerMinute` (30 by default).
- The client's files are limited by address to `RateLimits:FilePermitsPerMinute` (300 by default), since they are served
  before sign-in.

Addresses are those the listed proxies give, and an IPv6 address counts by its first 64 bits. Each process counts
separately, so three processes allow up to three times each limit; set a hard limit at the gateway.

A service with its own limits sets `web with { OwnRateLimits = options => ... }`, applied after the package's, so what
it sets wins, such as its own `GlobalLimiter` or `OnRejected`. `RateLimits.SignIn`, `RateLimits.Costly`, and the file
limit remain. The `RateLimits` section may then hold the service's own settings; set
`OwnRateLimitSettings = typeof(MyRateLimits)` to keep rejecting unknown keys, or the section is not validated.

## Output caching

An endpoint whose response is the same for everyone for a while, such as a price list, adds
`.CacheAnswers(TimeSpan.FromMinutes(5))`. The server serves the same GET or HEAD from its cache, and tells the browser
it may cache the response as long, with `Cache-Control: public, max-age=300`. A request from a signed-in person, or a
response that is not a 200 or sets a cookie, is never cached; a result with no status, such as a file, counts as a 200.
An endpoint that sets `Cache-Control` itself keeps its value, though the server may still cache its 200.

The cache uses at most `OutputCache:SizeLimitMegabytes` (32 by default), paths are case-sensitive, and each process has
its own. A cached response still counts toward the rate limits. Controllers use it too, such as
`app.MapControllers().CacheAnswers(...)`.

Every response under `WebPipeline.ApiPrefix` with no `Cache-Control` is sent with `private, no-store`, so neither the
browser nor a proxy keeps a person's data or shows it again after sign-out. A service with no API sets
`ApiPrefix = null`.

## Cross-origin requests

An endpoint that other sites' pages may read adds `.AllowCrossOrigin()`, and the sites are listed in
`Cors:AllowedOrigins` as a browser sends them, such as `https://tools.example.com`. An origin with a path, a trailing
slash, or a wildcard stops the app from starting. Other sites may use only GET and HEAD, without credentials, and may
read a 429's `Retry-After`. Each allowed origin has its own cached response.

## Client files and pages

The client's build in `wwwroot` is served compressed: HTML, CSS, JavaScript, and SVG, plus types the service adds, such
as `web with { CompressedFileTypes = [.. web.CompressedFileTypes, "application/json"] }` for a search index. A file
whose name holds a content hash, such as `main-RWNBKTSF.js` or `_astro/index.DiD7r5gU.js`, may be cached for a year;
pages are revalidated on each use.

Any other path is a page: the prerendered `privacy/index.html` for `/privacy`, otherwise `index.csr.html` or
`index.html`. A missing file or API route is a 404, never a page, as is any method but GET and HEAD and any path under
`/health`, where the service defaults answer probes on a separate port. The app host's `WithClient`, in
`Meadowlark.Foundation.AppHost`, puts the client's build in `wwwroot` when published.

A static site sets its layout with `MapClientPages("api", ClientPageLayout.FilePerPage)` for one file per page, such as
`guides/setup.html` for `/guides/setup` (Astro's `build.format: 'file'`), or `ClientPageLayout.FolderPerPage` for
`guides/setup/index.html` (Astro's default). `/` is `index.html`, and any other path is answered 404 with the site's
`404.html`.

## API compression

API responses are not compressed by default, so a secret is never compressed beside data from the request (BREACH). An
API in which no response holds a secret, such as a token, sets `CompressApi`; its JSON and problem responses are then
compressed with Brotli or gzip at the fastest level, over HTTPS too. A cached response is stored uncompressed and
compressed per request. An endpoint whose response must not be compressed sets
`context.Features.GetRequiredFeature<IHttpsCompressionFeature>().Mode = HttpsCompressionMode.DoNotCompress` before it
writes.

```csharp
app.UseWebDefaults(new WebPipeline { ApiPrefix = "api", CompressApi = true });
```

A custom pipeline calls `UseApiCompression("api")` after `UseSecurityHeaders` and before `UseRouting`, which the app
checks at startup.
