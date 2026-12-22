# Meadowlark.Foundation.Web

Secure ASP.NET Core defaults for a web API that serves its own client, from forwarded headers to sessions, rate limits
and the client's pages.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddWebDefaults();
builder.AddOpenIdSignIn(); // from Meadowlark.Foundation.Web.SignIn
var app = builder.Build();

app.UseWebDefaults();
var api = app.MapApi();
api.MapGet("orders/{id}", GetOrder);
```

`MapApi` maps a route group under `api`, the session at `api/session`, and the client's pages for every other path.
Controllers mapped on the group, with `app.MapApi().MapControllers()`, answer under the prefix too. The pipeline steps are in `Meadowlark.Foundation.Web`, the session types in `Meadowlark.Foundation.Web.Sessions`, and
registration in `Meadowlark.Foundation.Web.DependencyInjection`.

## Pipeline

A `WebPipeline` changes what `UseWebDefaults` adds, such as the API's prefix or the content security policy.

```csharp
app.UseWebDefaults(new WebPipeline { ApiPrefix = "v1", ServesClientFiles = false });
```

A service that needs its own middleware between the steps adds them itself, in this order. The app fails to start,
naming the step, when one is missing or out of place.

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

## Configuration

`AddWebDefaults` binds `ForwardedHeaders`, `Hsts`, `RateLimits`, `Cors` and `OutputCache` to the settings records on
`WebDefaults`, and `AddCookieSignIn` binds `SignIn` to `SignInSettings`. A value set in code overrides configuration,
and an unknown key stops the app from starting.

```csharp
builder.AddWebDefaults(web => web with
{
    RateLimits = web.RateLimits with { PermitsPerMinute = 600 },
});
```

## Proxies and hosts

Only proxies listed in `ForwardedHeaders` may forward a request's scheme and address, and outside Development
`AllowedHosts` must name the hosts the service answers to. HTTPS is required outside Development, and request bodies are
limited to one megabyte unless an endpoint allows more.

```shell
ForwardedHeaders__KnownNetworks__0=10.0.0.0/8
AllowedHosts=app.example.com;www.example.com
```

## Browser protections

Every response carries a content security policy and headers that forbid sniffing and framing, and an unsafe request
from another site is refused. `SecurityHeaders` holds the policies; a static site that writes its own policy into each
page uses `StaticSitePolicy`.

```csharp
app.UseWebDefaults(new WebPipeline { ContentSecurityPolicy = SecurityHeaders.StaticSitePolicy });
```

## Errors and validation

Every error is answered as `application/problem+json`. An expected failure is a value returned from `Problems`, with a
code for the client to word, and an endpoint on `MapApi`'s group answers a request that breaks its data annotations the
same way without running.

```csharp
api.MapPost("orders/{id}/cancel", async Task<IResult> (Guid id, Orders orders) =>
    await orders.CancelAsync(id) ? Results.NoContent() : Problems.Failed(409, "orderShipped"));
```

When a dependency is temporarily unavailable, throw `ServiceUnavailableException` to answer 503 with `Retry-After`.

```csharp
throw new ServiceUnavailableException { Code = "pricesUnavailable", RetryAfter = TimeSpan.FromSeconds(30) };
```

## Pages

`OkOrBadCursor` answers with a `Page` from `Meadowlark.Foundation.Platform`, or with a 400 problem whose code is
`badCursor` when there is none, so the client starts again from the first page.

```csharp
api.MapGet("/orders", async (string? after, IOrders orders, CancellationToken cancellationToken) =>
    (await orders.ListAsync(new PageRequest(after), cancellationToken)).OkOrBadCursor(OrderSummary.Of));
```

## Sessions

`AddCookieSignIn` keeps a session in a secure cookie and requires a signed-in person on every endpoint that does not
allow anonymous requests. Signing out ends every session of the person: on every instance when
`AddPostgresSessions` keeps the sessions, and otherwise on every instance that shares the `IDistributedCache`.

```csharp
builder.AddCookieSignIn(signIn => signIn with { IdleTimeout = TimeSpan.FromMinutes(20) });
builder.AddSessionDetails<PersonDetails>(); // adds the service's own fields to api/session
builder.AddPersonCheck<AccountCheck>();      // ends the session of a deleted account
```

`AddOpenIdSignIn` in `Meadowlark.Foundation.Web.SignIn` signs people in through an OpenID Connect provider. A service
that signs people in another way registers its own `ISessionSignIn`, or uses `SessionSignInAttribute` on a controller.

## Roles

`AddPersonRoles` adds each request's roles from the service's `IPersonRoles`, read on every request so a change applies
at once. An endpoint or group requires any of its roles with `RequireRole`.

```csharp
builder.AddPersonRoles<AdminTable>();
api.MapGroup("admin").RequireRole("admin");
```

When the roles cost more than a one-row read, such as a call to another process, pass a `PersonRolesCaching`: answers
are kept for a short while, and recent roles serve while a new answer is late.

```csharp
builder.AddPersonRoles<WorkerRoles>(new PersonRolesCaching { FreshFor = TimeSpan.FromSeconds(30) });
```

## Rate limits

Each signed-in person, or each address, has a request limit, and stricter policies in `RateLimits` cover sign-in and
costly endpoints. Each process counts on its own, so set a hard limit at the gateway too.

```csharp
api.MapPost("sign-in/code", CheckCode).RequireRateLimiting(RateLimits.SignIn);
api.MapPost("reports", BuildReport).RequireRateLimiting(RateLimits.Costly);
```

## Caching

An endpoint whose response is the same for everyone for a while caches it on the server and in the browser with
`CacheAnswers`. Every other API response is sent with `Cache-Control: private, no-store`.

```csharp
api.MapGet("prices", GetPrices).AllowAnonymous().CacheAnswers(TimeSpan.FromMinutes(5));
```

## Cross-origin requests

An endpoint that other sites may read adds `AllowCrossOrigin`, and the sites are listed in `Cors:AllowedOrigins`.

```csharp
api.MapGet("prices", GetPrices).AllowAnonymous().AllowCrossOrigin();
```

## Client files and pages

The client's build in `wwwroot` is served compressed, with hashed files cached for a year, and any other path is a page.
A static site picks its page layout with `ClientPageLayout`.

```csharp
app.UseWebDefaults(new WebPipeline { ClientPages = ClientPageLayout.FilePerPage });
```

## API compression

API responses are not compressed, so a secret is never compressed beside data from the request. An API whose responses
hold no secrets sets `CompressApi`.

```csharp
app.UseWebDefaults(new WebPipeline { CompressApi = true });
```

## OpenAPI

`AddTooManyRequestsDocumentation` documents the rate limits' 429, and `FitForGeneratedClients` shapes the document for a
generated client. `KeptOpenApiDocument` in `Meadowlark.Foundation.Web.Testing` checks it against the kept copy.

```csharp
builder.Services.AddOpenApi(options => options
    .AddTooManyRequestsDocumentation()
    .FitForGeneratedClients("Orders API"));
```

## Job board

`MapJobBoard` serves the status of this process's scheduled jobs from `Meadowlark.Foundation.Jobs` to people with one of
the given roles.

```csharp
api.MapJobBoard("jobs", "admin");
```

When the jobs run in another process, such as a worker, that process sends `JobOnBoard.Of` for each status over the
app's own transport, and an endpoint of the API returns the list.
