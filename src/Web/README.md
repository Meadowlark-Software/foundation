# Meadowlark.Foundation.Web

Provides secure ASP.NET Core defaults for a web API that serves its own client, from forwarded headers to sessions,
rate limits, and the client's pages.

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
To put controllers under the same prefix, call `app.MapApi().MapControllers()`. The pipeline steps are in
`Meadowlark.Foundation.Web`, the session types in `Meadowlark.Foundation.Web.Sessions`, and the registration methods in
`Meadowlark.Foundation.Web.DependencyInjection`.

## Pipeline

A `WebPipeline` changes what `UseWebDefaults` adds, such as the API's prefix or the content security policy.

```csharp
app.UseWebDefaults(new WebPipeline { ApiPrefix = "v1", ServesClientFiles = false });
```

To run your own middleware between the steps, add each step yourself, in this order.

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

`AddWebDefaults` binds `ForwardedHeaders`, `Hsts`, `RateLimits`, `Cors`, and `OutputCache` to the settings records on
`WebDefaults`, and `AddCookieSignIn` binds `SignIn` to `SignInSettings`. A value set in code overrides configuration.

```csharp
builder.AddWebDefaults(web => web with
{
    RateLimits = web.RateLimits with { PermitsPerMinute = 600 },
});
```

## Proxies and hosts

Only proxies listed in `ForwardedHeaders` may forward a request's scheme and address. Outside Development,
`AllowedHosts` must name the hosts the service answers to, and the app sends HSTS and marks every cookie `Secure`.

```shell
ForwardedHeaders__KnownNetworks__0=10.0.0.0/8
AllowedHosts=app.example.com;www.example.com
```

## Browser protections

Every response carries a content security policy and headers that forbid MIME sniffing and framing. An unsafe request,
such as a POST, from another site is refused. `SecurityHeaders` holds the policies. For a static site that writes its
own policy into each page, use `StaticSitePolicy`.

```csharp
app.UseWebDefaults(new WebPipeline { ContentSecurityPolicy = SecurityHeaders.StaticSitePolicy });
```

## Errors and validation

Every error is answered as `application/problem+json`. For an expected failure, return a result from `Problems` with a
code that the client turns into a message. An endpoint on `MapApi`'s group answers a request that breaks its data
annotations the same way, without running.

```csharp
api.MapPost("orders/{id}/cancel", async Task<IResult> (Guid id, Orders orders) =>
    await orders.CancelAsync(id) ? Results.NoContent() : Problems.Failed(409, "orderShipped"));
```

When a dependency is temporarily unavailable, throw `ServiceUnavailableException` to answer 503 with `Retry-After`.

```csharp
throw new ServiceUnavailableException { Code = "pricesUnavailable", RetryAfter = TimeSpan.FromSeconds(30) };
```

## Pages

`OkOrBadCursor` returns a `Page` from `Meadowlark.Foundation.Platform`. If the page is `null` because its cursor was not
valid, it returns a 400 problem that tells the client to start again from the first page.

```csharp
api.MapGet("/orders", async (string? after, IOrders orders, CancellationToken cancellationToken) =>
    (await orders.ListAsync(new PageRequest(after), cancellationToken)).OkOrBadCursor(OrderSummary.Of));
```

## Sessions

`AddCookieSignIn` keeps a session in a secure cookie and requires a signed-in person on every endpoint that does not
allow anonymous requests. Signing out ends every session of the person: on every instance if `AddPostgresSessions` keeps
the sessions; otherwise, on every instance that shares the `IDistributedCache`.

```csharp
builder.AddCookieSignIn(signIn => signIn with { IdleTimeout = TimeSpan.FromMinutes(20) });
builder.AddSessionDetails<PersonDetails>(); // adds the service's own fields to api/session
builder.AddPersonCheck<AccountCheck>();      // ends the session of a deleted account
```

A session ends with the browser unless `SignInSettings.IsPersistent` is set. For an app on a person's own phone, keep it
longer:

```csharp
builder.AddCookieSignIn(signIn => signIn with
{
    IsPersistent = true,
    IdleTimeout = TimeSpan.FromDays(30),
    MaxAge = TimeSpan.FromDays(180),
});
```

With neither `AddPostgresSessions` nor a cache of its own, an app forgets sign-outs when it restarts. The browser that
signed out stays signed out, but the person's other sessions, or a copy of the cookie, open again until `MaxAge`. If
sessions outlast a restart, register an `IDistributedCache` that persists. To end every session at once, delete the data
protection keys and restart the app.

`AddOpenIdSignIn` in `Meadowlark.Foundation.Web.SignIn` signs people in through an OpenID Connect provider. A service
that signs people in another way registers its own `ISessionSignIn`, or uses `SessionSignInAttribute` on a controller.

## Roles

`AddPersonRoles` adds a person's roles from the service's `IPersonRoles`. They are read on every request, so a change
applies at once. `RequireRole` restricts an endpoint or group to people with at least one of the given roles.

```csharp
builder.AddPersonRoles<AdminTable>();
api.MapGroup("admin").RequireRole("admin");
```

When reading the roles costs more than a one-row read, such as a call to another process, pass a `PersonRolesCaching`
to cache them for a short time.

```csharp
builder.AddPersonRoles<WorkerRoles>(new PersonRolesCaching { FreshFor = TimeSpan.FromSeconds(30) });
```

## Rate limits

Each signed-in person, or each address when no one is signed in, has a request limit. The policies in `RateLimits` set
stricter limits for sign-in and costly endpoints. Each process counts separately, so also set a hard limit at the
gateway.

```csharp
api.MapPost("sign-in/code", CheckCode).RequireRateLimiting(RateLimits.SignIn);
api.MapPost("reports", BuildReport).RequireRateLimiting(RateLimits.Costly);
```

## Caching

`CacheAnswers` caches a response on the server and in the browser. Use it on an endpoint whose response is the same for
everyone. Other API responses are sent with `Cache-Control: private, no-store`, unless the endpoint sets its own.

```csharp
api.MapGet("prices", GetPrices).AllowAnonymous().CacheAnswers(TimeSpan.FromMinutes(5));
```

## Cross-origin requests

To let other sites read an endpoint's responses, call `AllowCrossOrigin` and list the sites in `Cors:AllowedOrigins`.

```csharp
api.MapGet("prices", GetPrices).AllowAnonymous().AllowCrossOrigin();
```

## Client files and pages

The client's build in `wwwroot` is served compressed, and files named by a content hash are cached for a year. Any other
path outside the API is a page. For a static site, choose the page layout with `ClientPageLayout`.

```csharp
app.UseWebDefaults(new WebPipeline { ClientPages = ClientPageLayout.FilePerPage });
```

## API compression

API responses are not compressed by default, because compressing a secret beside data from the request lets an attacker
guess it (BREACH). Set `CompressApi` only if no response holds a secret beside such data.

```csharp
app.UseWebDefaults(new WebPipeline { CompressApi = true });
```

## OpenAPI

`AddTooManyRequestsDocumentation` documents the rate limits' 429, and `FitForGeneratedClients` shapes the document for a
generated client. To check the document against a kept copy, use `KeptOpenApiDocument` in
`Meadowlark.Foundation.Web.Testing`.

```csharp
builder.Services.AddOpenApi(options => options
    .AddTooManyRequestsDocumentation()
    .FitForGeneratedClients("Orders API"));
```

## Native AOT

An app that uses minimal APIs can be published with native AOT, with this package and `Meadowlark.Foundation.Web.SignIn`.
Controllers cannot, and neither can settings bound with `AddSettings`; use `PlainSettings` in
`Meadowlark.Foundation.Hosting`.

List every type an endpoint takes or returns, and the details `ISessionDetails` returns, in a JSON context:

```csharp
builder.Services.ConfigureHttpJsonOptions(json =>
    json.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJson.Default));

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Order))]
internal sealed partial class AppJson : JsonSerializerContext;
```

The context also keeps the types' validation rules, which trimming would otherwise remove. In such an app, `MapApi`
therefore fails to start if an endpoint takes a type that no context lists, such as one with its own `BindAsync`. If the
type has no rules, mark it `[SkipValidation]`.

## Job board

`MapJobBoard` serves the status of this process's scheduled jobs from `Meadowlark.Foundation.Jobs` to people with one of
the given roles.

```csharp
api.MapJobBoard("jobs", "admin");
```

If the jobs run in another process, such as a worker, have that process send `JobOnBoard.Of` for each status over the
app's own transport, and return the list from an endpoint of the API.
