# Meadowlark.Foundation.Web.Testing

Test helpers that send real HTTP through a service's whole pipeline: a web site on its own loopback port, an API site
that runs a slice's endpoints behind the web defaults with a test sign-in, and a check of the kept OpenAPI document.

## Loopback site

`LoopbackSite` runs a service's registrations and pipeline on Kestrel, on a free loopback port, so the pipeline handles
connections, addresses and headers as in production and tests can run in parallel. `LoopbackSiteOptions` sets the
registrations, the pipeline, the environment and the settings. `Logs` holds everything the site logs.

```csharp
await using var site = new LoopbackSite(new LoopbackSiteOptions
{
    Settings = new Dictionary<string, string?> { ["RateLimits:PermitsPerMinute"] = "3" },
    Register = builder =>
    {
        builder.AddWebDefaults();
        builder.AddOrders();
    },
    Pipeline = app => app.UseOrders(),
});
await site.StartAsync(cancellationToken);

using var response = await site.Client.GetAsync("/api/orders", cancellationToken);

Assert.Contains(site.Logs.GetSnapshot(), logged => logged.Level == LogLevel.Warning);
```

`Client` keeps no cookies, so each test sends the ones it means to. `ClientKeepingCookies` creates a client that keeps
them as a browser does, including the session's Secure cookie over plain HTTP; `LoopbackCookies` is its handler, for a
test's own client.

With `TestSignIn` set, the site maps a test sign-in, and `ClientSignedInAsAsync` creates a client holding the service's
own session for whoever the test says.

```csharp
await using var site = new LoopbackSite(new LoopbackSiteOptions { TestSignIn = true, Register = ..., Pipeline = ... });
await site.StartAsync(cancellationToken);

var ada = await site.ClientSignedInAsAsync(key: "5", name: "Ada", cancellationToken: cancellationToken);
```

## API site

`ApiSite` runs a slice's endpoints behind `UseWebDefaults` from `Meadowlark.Foundation.Web`, as the service does, so
they run behind the cross-site guard, the security headers, the problem responses and the rate limits.
`ClientSignedInAs` creates a client signed in as whoever the test says, and `Client` sends requests from no one.

```csharp
await using var site = new ApiSite(new ApiSiteOptions
{
    Register = builder => builder.Services.AddSingleton(notes),
    Map = api => api.MapNotes(),
});
await site.StartAsync(cancellationToken);

var ada = site.ClientSignedInAs(key: "4f1c2a9e", name: "Ada");
using var created = await ada.PostAsJsonAsync("/api/notes", new NewNote { Text = "Buy milk" }, cancellationToken);
using var refused = await site.Client.GetAsync("/api/notes", cancellationToken);
```

`ApiSiteOptions.Controllers` hosts controllers under the prefix too, as `MapApi().MapControllers()` does in the service,
and only those given.

```csharp
await using var site = new ApiSite(new ApiSiteOptions { Controllers = [typeof(NotesController)] });
```

`ApiSiteOptions.Web` and `Pipeline` change the web defaults and the pipeline as the service's own `AddWebDefaults` and
`UseWebDefaults` do. `ClientSignedInWithClaims` adds claims of the test's own, and `SignedOutEverywhere` records whom
the endpoints signed out.

## Signed-in principals

`TestPeople.SignedIn` builds a principal with the claims Foundation's sign-in gives, for a unit test that calls a
controller or handler directly.

```csharp
var controller = new NotesController(notes)
{
    ControllerContext = new ControllerContext
    {
        HttpContext = new DefaultHttpContext { User = TestPeople.SignedIn(key: "5", name: "Ada", roles: ["admin"]) },
    },
};
```

## Kept OpenAPI document

`KeptOpenApiDocument.AssertServedAsync` checks the document a service keeps for its client's generated types against
the one the API serves. When they differ, it writes the served one over the kept one and throws
`OpenApiDocumentChangedException`, so the test fails once and the change shows in review beside the code that caused it.

```csharp
[Fact]
public async Task TheKeptApiDocumentIsTheOneTheApiServes() =>
    await KeptOpenApiDocument.AssertServedAsync(
        site.Client, Path.Combine(repositoryRoot, "openapi", "orders-api.json"), cancellationToken);
```

`AssertMadeAsync` does the same from an app that is built but not started, for a host that cannot start in a test, and
`AssertBuiltAsync` from the file an API's build writes, for a test with no host.
