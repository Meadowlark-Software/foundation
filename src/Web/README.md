# Meadowlark.Foundation.Web

What every web API that serves its own client shares. The steps are in `Meadowlark.Foundation.Web`; registration is in
`Meadowlark.Foundation.Web.DependencyInjection`.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddWebDefaults();
builder.AddOpenIdSignIn();
var app = builder.Build();

app.UseWebDefaults();
var api = app.MapApi("api");
// the API's endpoints, on api
```

`MapApi("api")` maps the group the API's endpoints go on, the session under it at `api/session`, and the client's
pages for every path outside it, so the three agree on the prefix. A service that needs them apart calls
`app.MapSession("api/session")` and `app.MapClientPages("api")` itself, with `app.MapGroup("api")` for its endpoints.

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
- a step runs without `AddWebDefaults`;
- `MapApi` or `MapSession` runs without `AddOpenIdSignIn` or `AddCookieSignIn`;
- outside development, `AddOpenIdSignIn` has no provider: `SignIn:OpenId:Authority` and `SignIn:OpenId:ClientId`.

Every setting below is read from configuration, and the composition root may change any of them in code, on top of
what configuration says; the result is checked as configuration alone is, so a value that would stop the start still
does. `AddWebDefaults` takes the `ForwardedHeaders`, `Hsts`, `RateLimits`, `Cors` and `OutputCache` sections as a `WebDefaults`, and
`AddCookieSignIn` the `SignIn` section as a `SignInSettings`, and `AddOpenIdSignIn` the `SignIn:OpenId` section as an
`OpenIdSignInSettings`, each a record to return changed with `with`:

```csharp
builder.AddWebDefaults(web => web with
{
    Hsts = web.Hsts with { IncludeSubDomains = true },
    RateLimits = web.RateLimits with { PermitsPerMinute = 600 },
});
builder.AddCookieSignIn(signIn => signIn with { IdleTimeout = TimeSpan.FromMinutes(20) });
```

A value set in code wins over configuration, and one it leaves keeps what configuration says, so a setting that differs
between environments stays in configuration. A key in the `ForwardedHeaders`, `Hsts`, `RateLimits`, `Cors` or `OutputCache` section that is
none of the settings below, such as a misspelled one, stops the start, naming it, rather than changing nothing.

- **Forwarded headers.** Only listed proxies may say how a request reached them: `ForwardedHeaders:KnownProxies`,
  `KnownNetworks` (such as `ForwardedHeaders__KnownNetworks__0=10.0.0.0/8`) and `ForwardLimit`, the number of proxies in
  front of the API. A mistyped entry stops the start. Outside development, a request whose scheme an unlisted proxy
  forwarded is answered 400, and the proxy's address is logged once as an error, rather than answered as if every
  visitor came from the proxy over plain HTTP; in development its headers are ignored and its address is logged once as
  a warning. A forwarded address alone is not refused, as a proxy in front of the browser may add it. When `ASPNETCORE_FORWARDEDHEADERS_ENABLED` is set, ASP.NET reads them itself, with the same
  options, except that it no longer trusts the machine itself and, with no proxy listed, would trust every sender; so then
  the start stops unless a proxy is listed or `ForwardedHeaders:TrustAnyProxy=true`. Set that only where nothing but the
  platform's ingress can reach the API, as on Azure Container Apps, whose ingress has no fixed address.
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
  no framing, plugins, or base URL or forms elsewhere. With `ApiPrefix` set, the API's answers carry a policy of their
  own, `SecurityHeaders.ApiPolicy` unless set, which lets nothing load from them:

  ```csharp
  app.UseWebDefaults(new WebPipeline { ContentSecurityPolicy = SecurityHeaders.StaticSitePolicy, ApiPrefix = "api" });
  ```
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
- **Sign-in.** `AddCookieSignIn` keeps a session in a `__Host-session` cookie: sent only to this host, over HTTPS, with
  the site's own requests, and never readable by scripts. A session ends after `SignIn:IdleTimeout` unused (an hour
  unless set), each use past halfway renewing it, and `SignIn:MaxAge` after signing in (twelve hours unless set),
  however much it is used. Every endpoint needs a signed-in person unless it allows anonymous requests (`csharp 26`);
  the client's pages do. A request without a session is answered 401, and one its person may not make 403, never a
  redirect. `AddOpenIdSignIn`, below, signs people in; without it the app does, with `HttpContext.SignInAsync` once it has checked who they are;
  `MapApi("api")`, or `MapSession("api/session")`, answers at `api/session` who is signed in, as `{ "name": ..., "roles": [...] }`, and ends the session on DELETE. The
  session is kept only in the cookie unless the service keeps it on the server, so ending it clears the browser's copy
  and no other: a copy taken before then still works until it times out. `AddPostgresSessions` in
  `Meadowlark.Foundation.Persistence.Postgres` keeps it in the service's database instead, so ending it ends every copy,
  and every session of one person can be ended at once. A service run in more than one process must share its data
  protection keys, or a session from one is refused by another: `AddPostgresDataProtection` there keeps them in its
  database. To check each session yourself, such as whether its person may still sign in, pass the cookie's options
  to `AddCookieSignIn(options => options.Events.OnValidatePrincipal = ...)`, the place for the cookie's events: your
  `OnValidatePrincipal` runs only for a session within its age limit, and your `OnSigningIn` after the package's. The
  cookie itself stays the package's: a change to its name, path, domain, `SecurePolicy`, `HttpOnly` or `SameSite`,
  there or anywhere else, stops the start with a message naming it, since each keeps it to this host, over HTTPS, from
  the site's own pages and away from scripts. To change the timeouts too, pass both, as
  `AddCookieSignIn(signIn => signIn with { ... }, options => ...)`. The redirects stay the package's, and `EventsType`
  is refused, since its events would skip the age limit.
- **Signing in.** `AddOpenIdSignIn` signs people in through any OpenID Connect provider, such as Microsoft Entra ID,
  Google, Auth0 or Keycloak, into the session `AddCookieSignIn` keeps, which it calls unless the service already has (to
  change the session's timeouts, call `AddCookieSignIn(signIn => ...)` first). Register the service with the provider
  as a web application, with `https://<host>/signin-oidc` as its redirect URI, and give it the provider's address in
  `SignIn:OpenId:Authority` and the client ID in `SignIn:OpenId:ClientId`, and, if the provider gave one, its secret in
  `SignIn:OpenId:ClientSecret`, from a secret store or the environment (`SignIn__OpenId__ClientSecret`), never a
  tracked file. The client sends the browser to `api/session/sign-in?returnUrl=/a/place`, which `MapApi` maps: it goes
  to the provider, by the authorization code flow with PKCE, and comes back to that place on this site, signed in; a
  place on another site is answered 400 (`returnUrl`: `notOwnPlace`). The person's key, the `NameIdentifier` claim, is
  the provider's `sub`, and their name, the `Name` claim, its `name` claim, or `SignIn:OpenId:NameClaim`, falling back
  to `preferred_username`; the session keeps no other claim and none of the provider's tokens. Only that endpoint goes
  to the provider: any other request without a session is still answered 401. The provider answers in the query, a
  GET, which the cross-site guard lets through; its correlation cookies are `SameSite=None`, so they come back with
  it, and the session cookie it sets, `SameSite=Strict`, goes with every request the client's page makes once it has
  loaded. A sign-in that fails on the way back is logged as a warning and sent back to its place, signed out. Signing
  out ends the session here, not at the provider, which may let the person straight back in until its own session
  ends. The provider's options are the package's to set: `AddOpenIdSignIn(openId => openId with { ... }, options =>
  ...)` may add scopes and events, and your `OnTokenValidated` runs on the principal already cut to the key and name,
  so it reads anything more from `context.SecurityToken`; a change to the response type or mode, PKCE, the nonce, the
  ID token's checks, the sign-in scheme or, outside development, HTTPS for the metadata stops the start, naming it. In
  development with no `SignIn:OpenId:Authority`, it signs people in by name instead, with a warning in the log: a POST
  of `{ "name": "Ada" }` to `api/session/development` signs in `Ada`, whose key is `development:Ada`, and a GET there
  answers 204, for the client to show its form. That endpoint exists only then, and answers only a request from a
  loopback address, as the client's development server's are, so a host started as Development by mistake, where others
  can reach it, lets none of them sign in; to anyone else it answers 404. Outside development, with no provider,
  the app refuses to start, except in the build that writes the OpenAPI document, which signs no one in.
- **Roles.** `builder.AddPersonRoles<AdminTable>()` gives each request's person the roles an `IPersonRoles` of the
  service's own says they have, asked once a request from its scope, so it may read the service's database and a change
  counts from the person's next request; the session cookie never holds them. `SignIn:OpenId:RoleClaim`, such as
  `roles` for Microsoft Entra ID's app roles, keeps the provider's roles in the session too. An endpoint or a group adds
  `.RequireRole("admin")`, or several roles, any of which lets a person in: anyone else signed in is answered 403 and no
  one signed in 401, each as a problem. `api/session` answers the roles in order, `{ "name": ..., "roles": [...] }`,
  for the client to show only what the person may use; the API still checks each request.
- **Job board.** `api.MapJobBoard("jobs", "admin")` answers a GET of `api/jobs` with what each scheduled job of the
  process did last, from Hosting's `IJobBoard`, to a person with one of the roles given; it needs at least one, as a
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
  counts toward the rate limits. Each process keeps its own.
- **Other sites.** An endpoint that other sites' pages may read adds `.AllowCrossOrigin()`, and the sites are listed in
  `Cors:AllowedOrigins`, each as a browser sends it, such as `https://tools.example.com`; one with a path, a trailing
  slash or a wildcard stops the start. They may read with GET and HEAD only, without the person's cookies, and may read
  a 429's `Retry-After`. Each allowed origin has its own kept answer, so one site's CORS headers are never replayed to
  another.
- **The client.** The client's build in `wwwroot`, its pages included, is served compressed; the API's answers are
  not, so a secret is never compressed beside what a request put in the same answer (BREACH). A
  file whose name holds a content hash, such as `main-RWNBKTSF.js`, may be kept for a year; the pages are checked again
  on each use. Any other path is a page: the prerendered `privacy/index.html` for `/privacy`, else `index.csr.html` or
  `index.html`. A missing file or API route is a 404, never a page, and so is any method but GET and HEAD. A static
  site says how its build lays out its pages with `MapClientPages("api", ClientPageLayout.FilePerPage)`, for one file
  each, such as `guides/setup.html` for `/guides/setup` (Astro's `build.format: 'file'`), or
  `ClientPageLayout.FolderPerPage`, for `guides/setup/index.html` (Astro's default); `/` is `index.html`, and any
  other path is answered 404 with the site's own `404.html`.
