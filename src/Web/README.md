# Meadowlark.Foundation.Web

What every web API that serves its own client shares. The steps are in `Meadowlark.Foundation.Web`, and the types
of a person's session in `Meadowlark.Foundation.Web.Sessions`; registration is in
`Meadowlark.Foundation.Web.DependencyInjection`.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddWebDefaults();
builder.AddOpenIdSignIn(); // from Meadowlark.Foundation.Web.SignIn
var app = builder.Build();

app.UseWebDefaults();
var api = app.MapApi();
// the API's endpoints, on api
```

`MapApi()`, after `UseWebDefaults`, maps the group the API's endpoints go on, under the pipeline's `ApiPrefix`, `api`
unless told otherwise; the session under it at `api/session`, when sign-in is registered; and the client's pages for
every path outside it, so the headers, the session and the pages agree on the prefix, said once.
`new WebPipeline { ApiPrefix = "v1" }` puts the API elsewhere, and `ClientPages = ClientPageLayout.FilePerPage` serves
a static site's pages.

`UseWebDefaults` takes every step below in the order they need, with authentication and authorization only when they
are registered, as `AddOpenIdSignIn` and `AddCookieSignIn` do. Where a service differs, it says so with a `WebPipeline`: its own content
security policy, a policy of its own for the API's answers, or no client files for an API without a client of its own.

```csharp
app.UseWebDefaults(new WebPipeline { ContentSecurityPolicy = policy, ServesClientFiles = false });
```

A service that needs a step of its own between them, or a different order, calls the steps itself instead, in this
order:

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

The app refuses to start, with a message naming the step and where it goes, when:
- `UseClientFiles` is not followed by an explicit `UseRouting`;
- `UseRateLimits` is not after `UseRouting` and, with sign-in, `UseAuthentication`, or is not before `UseAuthorization`;
- a step runs without `AddWebDefaults`, or `AddWebDefaults` without any step, as when `UseWebDefaults` was forgotten;
- `MapSession` runs without `AddOpenIdSignIn` or `AddCookieSignIn`;
- outside development, `AddOpenIdSignIn`, from `Meadowlark.Foundation.Web.SignIn`, has no provider: `SignIn:OpenId:Authority` and `SignIn:OpenId:ClientId`;
- outside development, `AllowedHosts` is `*` or not set, with `AddWebDefaults`;
- outside development, nothing says where the data protection keys that open the sessions are kept, with
  `AddOpenIdSignIn` or `AddCookieSignIn`.

Every setting below is read from configuration, and the composition root may change any of them in code, on top of
what configuration says; the result is checked as configuration alone is, so a value that would stop the start still
does. `AddWebDefaults` takes the `ForwardedHeaders`, `Hsts`, `RateLimits`, `Cors` and `OutputCache` sections, and
`Kestrel:Limits:MaxRequestBodySize`, as a `WebDefaults`, and
`AddCookieSignIn` the `SignIn` section as a `SignInSettings`, each a record to return changed with `with`:

```csharp
builder.AddWebDefaults(web => web with
{
    Hsts = web.Hsts with { IncludeSubDomains = true },
    RateLimits = web.RateLimits with { PermitsPerMinute = 600 },
});
builder.AddCookieSignIn(signIn => signIn with { IdleTimeout = TimeSpan.FromMinutes(20) });
```

A value set in code wins over configuration, and one it leaves keeps what configuration says, so a setting that differs
between environments stays in configuration. A key in the `ForwardedHeaders`, `Hsts`, `RateLimits`, `Cors`,
`OutputCache` or `SignIn` section that is none of the settings below, at any depth, such as a misspelled one, stops the
start rather than changing nothing. The sections are checked as `AddSettings` checks a service's own, from
Meadowlark.Foundation.Hosting, and one message names every mistake in all of them by its configuration key.

- **Forwarded headers.** Only listed proxies may say how a request reached them: `ForwardedHeaders:KnownProxies`,
  `KnownNetworks` (such as `ForwardedHeaders__KnownNetworks__0=10.0.0.0/8`) and `ForwardLimit`, the number of proxies in
  front of the API. A mistyped entry stops the start. Outside development, a request whose scheme an unlisted proxy
  forwarded is answered 400, and the proxy's address is logged once as an error, rather than answered as if every
  visitor came from the proxy over plain HTTP; in development its headers are ignored and its address is logged once as
  a warning. A forwarded address alone is not refused, as a proxy in front of the browser may add it. When `ASPNETCORE_FORWARDEDHEADERS_ENABLED` is set, ASP.NET reads them itself, with the same
  options, except that it no longer trusts the machine itself and, with no proxy listed, would trust every sender; so then
  the start stops unless a proxy is listed or `ForwardedHeaders:TrustAnyProxy=true`. Set that only where nothing but the
  platform's ingress can reach the API, as on Azure Container Apps, whose ingress has no fixed address.
- **The edge.** Outside development, `AllowedHosts` must name the hosts the service is reached by, separated by `;`,
  such as `app.example.com;www.example.com`, or `*.example.com` for its subdomains: the start stops, naming the setting,
  when it is `*`, `0.0.0.0`, `[::]` or not set, and a request for any other host is answered 400 before anything reads it. Development,
  and the build that writes the OpenAPI document, answer for any host unless it is set. Kestrel sends no `Server` header, and reads no request body larger than
  `Kestrel:Limits:MaxRequestBodySize`, ASP.NET's own key, in bytes, or `WebDefaults.MaxRequestBodyBytes` in code, a
  megabyte unless set; a larger one is answered 413. An endpoint that takes more, such as an upload, says so itself
  with `[RequestSizeLimit(bytes)]` on a controller's action, or `.WithMetadata(new RequestSizeLimitAttribute(bytes))`
  on a minimal endpoint. The limit is Kestrel's, not IIS's or HTTP.sys's, and it wins over a `ConfigureKestrel` of the
  app's own registered before `AddWebDefaults`, so set it by the key or in `WebDefaults`.
- **HTTPS only.** Outside development, browsers are told to use HTTPS for a year and every cookie is Secure.
  `Hsts:IncludeSubDomains=true` covers subdomains too; set it only on a domain of your own.
- **Cross-site requests.** A request that changes something is refused with 403 when the browser's `Sec-Fetch-Site` says
  it came from anywhere but the site's own pages, which SameSite cookies alone do not stop for a sibling subdomain. A
  refusal is logged as a warning at most once a minute, with a count of those not logged since, so a page that sends
  many cannot fill the log. The `Meadowlark.Foundation.Web` meter counts every refusal, this one and the unlisted
  proxy's, as `meadowlark.web.refusals`, tagged by `reason`: `crossSite` or `unlistedProxy`.
- **Security headers.** Every answer, an error's included, carries the given content security policy and headers that
  forbid MIME sniffing, framing and device access. `SecurityHeaders.SameOriginPolicy` allows only the site itself. A
  static site whose build writes each page's script policy into a `<meta>`, with a hash of each script it inlines, as
  Astro's `security.csp` does, takes `SecurityHeaders.StaticSitePolicy`, which adds only what a `<meta>` cannot carry:
  no framing, plugins, or base URL or forms elsewhere. The API's answers, under `ApiPrefix`, `api` unless set, carry a
  policy of their own, `SecurityHeaders.ApiPolicy` unless set, which lets nothing load from them:

  ```csharp
  app.UseWebDefaults(new WebPipeline { ContentSecurityPolicy = SecurityHeaders.StaticSitePolicy, ApiPrefix = "api" });
  ```

  An endpoint that sets one of these headers itself keeps its own value, such as a feed answering with
  `Referrer-Policy: no-referrer`, as it keeps its own `Cache-Control`.
- **Problem details.** Every error is answered as `application/problem+json`, with the request's `traceId` to find it
  in the logs. An exception no endpoint caught is logged and answered 500 without its message, or with a bad request's
  own status; an error status with no body, such as a 404, the cross-site guard's 403 or a status set by an
  `IExceptionHandler` of the service's own, is given one. An expected
  failure is a value, not an exception, and its endpoint answers it with `Problems.Failed(409, "orderShipped")`, or
  `Problems.Invalid(("email", "taken"), ("items[0].name", "required"))` for a request with invalid fields. Both give
  codes rather than sentences, for the client to word in its own messages. A field is named by its path in the
  request's JSON; one named as in C#, such as `Items[0].Name` from a validator, is renamed to match.
- **Invalid requests.** Every endpoint on `MapApi`'s group checks its arguments, such as the record a request's body is
  read into, against the data annotations on their properties, at any depth, and their own `IValidatableObject`, and
  answers a request that breaks any as `Problems.Invalid` does, without running the endpoint. Each rule broken is a
  code: `required`, `tooLong`, `tooShort`, `outOfRange`, `notEmail`, `notUrl`, `notPhone`, `notMatching`,
  `notAllowed` or `notSame`, or the rule's `ErrorMessage` when it is set to a code, such as
  `[MinLength(10, ErrorMessage = "needsTenLetters")]`, or else the rule's name; a missing required value is only
  `required`. An endpoint whose arguments have no rules costs nothing. A group mapped some other way adds
  `.ValidateRequests()`. Rules about more than one request's fields, or about stored data, stay in the service, which
  answers with `Problems.Invalid` itself.
- **Missing fields.** A request body read into a record through its constructor, such as a positional record, must
  give every constructor parameter: one left out answers 400 as a bad request, where System.Text.Json would otherwise
  fill it with its type's default, such as a price of 0. A property that may be left out has a default value in the
  constructor, or is an `init` property instead.
- **Numbers and enums.** A number in JSON is only a number, where ASP.NET's web defaults also read one from a string
  and so type it in the API's document, and the generated client, as number or string. An enum is written and read by
  name, so the document and the client say `"Pending"`, not `1`, and no enum needs a `[JsonConverter]` of its own for
  the API. For `"pending"`, set `AddWebDefaults(web => web with { EnumNaming = JsonNamingPolicy.CamelCase })`. These
  and the rule on missing fields hold for minimal endpoints and controllers alike, but not for JSON the service writes
  elsewhere: an enum also sent over a message bus or stored keeps its `[JsonConverter]`.
- **Sign-in.** `AddCookieSignIn` keeps a session in a `__Host-session` cookie: sent only to this host, over HTTPS, with
  the site's own requests, and never readable by scripts. A session ends after `SignIn:IdleTimeout` unused (an hour
  unless set), each use past halfway renewing it, and `SignIn:MaxAge` after signing in (twelve hours unless set),
  however much it is used. Every endpoint needs a signed-in person unless it allows anonymous requests (`csharp 26`);
  the client's pages do. A request without a session is answered 401, and one its person may not make 403, never a
  redirect. `AddOpenIdSignIn`, from `Meadowlark.Foundation.Web.SignIn`, signs people in; without it the app does, with `HttpContext.SignInAsync` once it has checked who they are;
  `MapApi()` answers at `api/session` who is signed in, as `{ "name": ..., "roles": [...] }`, and ends the session on DELETE.
  `builder.AddSessionDetails<PersonDetails>()` adds `"details"`, what an `ISessionDetails` of the service's own says of
  the person, from the request's scope, such as its own id for them and what they may switch between, so the client
  learns it with the session rather than by asking again; a `ServiceUnavailableException` from it answers 503. The
  session is kept only in the cookie unless the service keeps it on the server. Ending it clears the browser's copy and
  records, in the app's `IDistributedCache`, when its person signed out, so every session of theirs signed in before
  then, in any browser and any copy of a cookie, is refused from its next request, on every instance that shares the
  cache; their next sign-in stands. `IPersonSignOuts.SignOutEverywhereAsync(person)` does the same for a person who is
  not the one asking, such as one an administrator bars, or whose roles changed. The cache is the app's choice, such as
  `AddStackExchangeRedisCache`, registered before or after `AddCookieSignIn`; without one, the sign-outs are kept in the
  process, which is enough only for a service run as one instance. The record lasts `SignIn:MaxAge`, as long as a
  session can, under the key `Meadowlark.Foundation.Web:signed-out:` and the person's key, so services that share a
  cache keep their own keys apart with an instance name, such as Redis's `InstanceName`. Outside development, a service
  left with the in-process cache logs a warning as it starts. With the cache out of reach,
  a session stands by its age alone, as it did before it was recorded, rather than everyone being signed out, and
  signing out still clears the browser's cookie and answers 204; the first is logged as a warning and the second as an
  error. Each call to the cache is given up after a second, and after a read fails the cache is not read for ten
  seconds, so an outage slows one request by a second at most and the rest not at all. `SignOutEverywhereAsync` lets the
  cache's exception, or a `TimeoutException`, go on instead, as its caller must know the sessions still
  stand. `AddPostgresSessions` in
  `Meadowlark.Foundation.Persistence.Postgres` keeps it in the service's database instead, so ending it removes it
  there too, and `IPersonSessions` ends every session of one person at once. Outside development, the service says where
  its data protection keys are kept, or refuses to start: ASP.NET's own choice, in a container, goes with it, so a
  restart would sign everyone out, and one process refuse a session from another. `AddPostgresDataProtection` there
  keeps them in its database, and ASP.NET's `PersistKeysToFileSystem` in a directory, such as a mounted volume. To end the session of a person who may no longer have one, such as one whose account was deleted,
  `builder.AddPersonCheck<AccountCheck>()` asks an `IPersonCheck` of the service's own, from each request's scope, for
  a request to an endpoint that needs a person: a session it refuses ends and the request is answered 401, as if no one
  had signed in. When it cannot tell, such as with its database down, it throws a `ServiceUnavailableException`, with a
  `Code` and a `RetryAfter` if it likes, and the request is answered 503 with the session kept, for the client to try
  again rather than send everyone to sign in. To handle the cookie's events yourself, pass the cookie's options
  to `AddCookieSignIn(options => options.Events.OnValidatePrincipal = ...)`, the place for the cookie's events: your
  `OnValidatePrincipal` runs only for a session within its age limit, and your `OnSigningIn` after the package's. The
  cookie itself stays the package's: a change to its name, path, domain, `SecurePolicy`, `HttpOnly` or `SameSite`,
  there or anywhere else, stops the start with a message naming it, since each keeps it to this host, over HTTPS, from
  the site's own pages and away from scripts. To change the timeouts too, pass both, as
  `AddCookieSignIn(signIn => signIn with { ... }, options => ...)`. The redirects stay the package's, and `EventsType`
  is refused, since its events would skip the age limit.
- **Signing in.** Sign-in through an OpenID Connect provider, with sign-in by name in development, is in
  `Meadowlark.Foundation.Web.SignIn`, whose `AddOpenIdSignIn` maps its endpoints under the session through
  `ISessionSignIn`. A service that signs people in some other way registers an `ISessionSignIn` of its own, or calls
  `HttpContext.SignInAsync` from its own endpoint. However a person signs in, a session kept in a store that the browser
  already held ends first, so the new one has a new key; the old session's person stays signed in elsewhere. A service that keeps to MVC controllers puts
  `[SessionSignIn("api/session")]` on its sign-in's controller, the session's path as `MapApi()` maps it: each
  action, such as `[HttpPost("sign-in")]`, answers under it, at `api/session/sign-in`, to anyone, limited by
  `RateLimits.SignIn`, and `MapControllers` maps it with the app's other controllers. An action that carries
  `[Authorize]`, or whose controller does, or whose route is absolute, such as `/elsewhere`, is left as it says: not
  opened to anyone nor limited as a sign-in. The actions are left out of the OpenAPI document, as `ISessionSignIn`'s
  endpoints are, unless the attribute says `Documented = true`, for a client whose types are generated from the
  document and that calls the sign-in through them, such as one that posts back a provider's code. The API group's conventions,
  such as `ValidateRequests`, are a minimal API's and do not reach it; `[ApiController]`'s take their place.
- **Roles.** `builder.AddPersonRoles<AdminTable>()` gives each request's person the roles an `IPersonRoles` of the
  service's own says they have, asked once a request from its scope, so it may read the service's database and a change
  counts from the person's next request; the session cookie never holds them. `SignIn:OpenId:RoleClaim`, such as
  `roles` for Microsoft Entra ID's app roles, keeps the provider's roles in the session too. An endpoint or a group adds
  `.RequireRole("admin")`, or several roles, any of which lets a person in: anyone else signed in is answered 403 and no
  one signed in 401, each as a problem. `api/session` answers the roles in order, `{ "name": ..., "roles": [...] }`,
  for the client to show only what the person may use; the API still checks each request. The roles are asked for
  only for a request routed to an endpoint that does not allow anonymous requests, so a client page, a sign-in or a
  404 never waits on them, and an endpoint open to everyone sees none. They are read in authentication, once routing
  has chosen the endpoint, so authentication goes after `UseRouting`, as `UseWebDefaults` has it, and middleware or an
  `app.Map` or `UseWhen` branch that runs outside an endpoint sees no roles. An `IPersonRoles` that cannot find them
  out for now, such as when the worker that owns them does not answer, throws `PersonRolesUnavailableException`, with
  `RetryAfter` if it knows when to ask again. Every request to an endpoint that needs someone signed in, the session's
  GET included, is then answered 503 as a problem with the code `rolesUnavailable`, and `Retry-After`, before
  authorization decides, for the client to say "try again" rather than "not allowed". It fails closed: no check, not
  even one that refuses a person for a role they have, such as `suspended`, runs without the roles. Endpoints open to
  everyone still answer.
- **A backend that is down.** An endpoint, or a controller, whose answer needs something that cannot be had for now,
  such as a worker that does not answer, throws `ServiceUnavailableException`, with `RetryAfter` if it knows when to ask
  again, and `Code` to name what is missing, such as `pricesUnavailable`. The request is answered 503 as a problem with
  that code, or `serviceUnavailable`, and `Retry-After` and `retryAfterSeconds` when a wait was given, rather than a
  500, and a warning is logged with the exception. An exception that another library throws for the same reason, such
  as a message bus's `TimeoutException` when a request gets no reply, is answered the same way when its type is listed
  in `web with { ServiceUnavailableExceptions = [typeof(TimeoutException)] }`; a type derived from one listed counts
  too. A `PersonRolesUnavailableException` is logged the same way.
- **OpenAPI.** `builder.Services.AddOpenApi(options => options.AddTooManyRequestsDocumentation())` says in the
  document, on each operation that declares a 429, that it carries `Retry-After`, in seconds, and a problem. Declare
  the 429 where the rate limits apply, such as on the API's group, with
  `api.ProducesProblem(StatusCodes.Status429TooManyRequests)`; an operation that declares none is left as it is.
  A client whose types are generated from the document, which the repository keeps (`csharp 27`), adds
  `options.FitForGeneratedClients("Orders API")`: each property whose C# type cannot
  be null is required, as the API always writes it, even one with a default; the title is the one given rather than
  the host's assembly's; and no servers are listed, whose address differs on every machine. `KeptOpenApiDocument`, in
  `Meadowlark.Foundation.Web.Testing`, checks the served document against the kept one.
- **Job board.** `api.MapJobBoard("jobs", "admin")` answers a GET of `api/jobs` with what each scheduled job of the
  process did last, from Jobs' `IJobBoard`, to a person with one of the roles given; it needs at least one, as a
  failure's error names its exception. The last pass's time is in `lastTookMilliseconds`; the Angular package's
  `JobOnBoard` is the client's type. Each process answers for itself, so behind a load balancer the board is the one
  process's that answered.
- **Rate limits.** A signed-in person, or an address not signed in, may make `RateLimits:PermitsPerMinute` requests a
  minute (300 unless set), and have `RateLimits:RequestsAtOnce` under way at once (8 unless set), with
  `RateLimits:RequestsWaiting` more waiting for a place, oldest first (32 unless set). Past that they are answered 429
  with `Retry-After` and a problem whose `retryAfterSeconds` says the same, for a client that reads only the body; a
  refusal for too many at once has no time to give, as a place frees when another request ends. An endpoint that signs
  people in, or checks a code or a password, adds `.RequireRateLimiting(RateLimits.SignIn)`, which allows each address
  `RateLimits:SignInPermitsPerMinute` (10 unless set). One that costs much more than a read, such as a search across
  many rows or a call to another service, adds `.RequireRateLimiting(RateLimits.Costly)`, which allows each person or
  address `RateLimits:CostlyPermitsPerMinute` (30 unless set). The client's files are counted on their own, by address,
  as they are served before sign-in is read: `RateLimits:FilePermitsPerMinute` a minute (300 unless set). Addresses are
  those the listed proxies give. An IPv6 address counts by
  its first 64 bits, which one home or server is given at once. Each process counts on its own, so a service run in
  three processes allows up to three times each limit; one that needs a hard limit sets it at its gateway. A service
  with limits of its own applies them with `web with { OwnRateLimits = options => ... }`, after the package's, so what
  it sets wins, such as its own `GlobalLimiter` or `OnRejected`; `RateLimits.SignIn`, `RateLimits.Costly` and the limit
  on the client's files stay, and the `RateLimits` section may then hold the service's own settings beside these. Naming
  the type it binds them to, `OwnRateLimitSettings = typeof(MyRateLimits)`, keeps a key that is neither its setting nor
  the package's stopping the start; without it, the section is not checked.
- **Kept answers.** An endpoint whose answer is the same for everyone for a while, such as a price list, adds
  `.CacheAnswers(TimeSpan.FromMinutes(5))`: the server answers the same GET or HEAD from what it kept, and the browser
  is told with `Cache-Control: public, max-age=300` that it may keep it as long. A request from a signed-in person, or
  an answer that is not a 200 or sets a cookie, is never kept. The kept answers take at most
  `OutputCache:SizeLimitMegabytes` (32 unless set), and two spellings of a path are two answers. A kept answer still
  counts toward the rate limits. Each process keeps its own. Controllers take it too, such as
  `app.MapControllers().CacheAnswers(...)`, and a controller's `NotFound()` is not kept, as a minimal endpoint's is not.
  A result that says no status, such as a file, counts as a 200, and one that turns out otherwise, such as a redirect,
  is not kept. An endpoint that sets `Cache-Control` itself keeps what it set; the server may still keep its 200.
- **Answers not kept.** Every answer under `WebPipeline.ApiPrefix` that says nothing of caching is sent with
  `Cache-Control: private, no-store`, so neither the browser nor a proxy keeps a person's data, nor shows it again from
  the back button after they sign out. An endpoint that `CacheAnswers` keeps its `public, max-age` for a 200 to someone
  not signed in, and one that sets `Cache-Control` itself, such as `no-cache`, keeps what it set, with `CacheAnswers` or
  without. A service with no API sets `ApiPrefix = null`, and then no answer is given one.
- **Other sites.** An endpoint that other sites' pages may read adds `.AllowCrossOrigin()`, and the sites are listed in
  `Cors:AllowedOrigins`, each as a browser sends it, such as `https://tools.example.com`; one with a path, a trailing
  slash or a wildcard stops the start. They may read with GET and HEAD only, without the person's cookies, and may read
  a 429's `Retry-After`. Each allowed origin has its own kept answer, so one site's CORS headers are never replayed to
  another.
- **The client.** The client's build in `wwwroot`, its pages included, is served compressed: HTML, CSS, scripts and
  SVG, and the types a service adds, such as
  `AddWebDefaults(web => web with { CompressedFileTypes = [.. web.CompressedFileTypes, "application/json"] })` for a
  search index of its own. The API's answers are
  not, unless the service asks, so a secret is never compressed beside what a request put in the same answer
  (BREACH). An API none of whose answers holds a secret, such as a token, beside what a request put in it sets
  `CompressApi`, with `ApiPrefix`, and its JSON and problem answers are compressed with Brotli or gzip at the fastest
  level, over HTTPS too; a kept answer is kept whole and compressed for each request as it accepts. One endpoint whose
  answer must not be compressed, such as one that holds a token, says so before it writes:
  `context.Features.GetRequiredFeature<IHttpsCompressionFeature>().Mode = HttpsCompressionMode.DoNotCompress`. A
  pipeline of its own calls `UseApiCompression("api")` after `UseSecurityHeaders` and before `UseRouting`, which the
  start checks:

  ```csharp
  app.UseWebDefaults(new WebPipeline { ApiPrefix = "api", CompressApi = true });
  ```

  A
  file whose name holds a content hash, such as `main-RWNBKTSF.js` or, in Astro's `_astro` folder,
  `_astro/index.DiD7r5gU.js`, may be kept for a year; the pages are checked again
  on each use. Any other path is a page: the prerendered `privacy/index.html` for `/privacy`, else `index.csr.html` or
  `index.html`. A missing file or API route is a 404, never a page, and so is any method but GET and HEAD, and any
  path under `/health`, where the service defaults answer their probes on a port of their own, so a probe pointed at
  the service's port fails rather than passing on a page. The app host's `WithClient`, in
  `Meadowlark.Foundation.AppHost`, puts the client's build in `wwwroot` when published. A static
  site says how its build lays out its pages with `MapClientPages("api", ClientPageLayout.FilePerPage)`, for one file
  each, such as `guides/setup.html` for `/guides/setup` (Astro's `build.format: 'file'`), or
  `ClientPageLayout.FolderPerPage`, for `guides/setup/index.html` (Astro's default); `/` is `index.html`, and any
  other path is answered 404 with the site's own `404.html`.
