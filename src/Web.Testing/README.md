# Meadowlark.Foundation.Web.Testing

Use this package to test a service's pipeline or endpoints over real HTTP on a loopback port, with a test sign-in, and
to check the OpenAPI document kept in its repository.

## Loopback site

`LoopbackSite` runs a service's registrations and pipeline on Kestrel, on a free loopback port. Use it to test the whole
pipeline as it runs in production. `LoopbackSiteOptions` sets what the site runs, and `Logs` holds what it logs.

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

`Client` keeps no cookies. `ClientKeepingCookies` creates a client that keeps them as a browser does, including the
session's Secure cookie over plain HTTP. For a client of your own, use its handler, `LoopbackCookies`.

Set `TestSignIn` to map a test sign-in. `ClientSignedInAsAsync` then creates a client that holds the service's own
session for the person you name.

```csharp
await using var site = new LoopbackSite(new LoopbackSiteOptions { TestSignIn = true, Register = ..., Pipeline = ... });
await site.StartAsync(cancellationToken);

var ada = await site.ClientSignedInAsAsync(key: "5", name: "Ada", cancellationToken: cancellationToken);
```

## API site

`ApiSite` runs a slice's endpoints behind `UseWebDefaults` from `Meadowlark.Foundation.Web`, as the service does.
`ClientSignedInAs` creates a client signed in as the person you name, and `Client` sends requests with no one signed in.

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

`ApiSiteOptions.Controllers` hosts the controllers you list, as `MapApi().MapControllers()` does in the service.

```csharp
await using var site = new ApiSite(new ApiSiteOptions { Controllers = [typeof(NotesController)] });
```

`ApiSiteOptions.Web` and `ApiSiteOptions.Pipeline` change the web defaults and the pipeline, as the service's own calls
to `AddWebDefaults` and `UseWebDefaults` do. `ClientSignedInWithClaims` adds other claims, and `SignedOutEverywhere`
lists the people the endpoints signed out.

## Signed-in principals

`TestPeople.SignedIn` creates a principal with the claims Foundation's sign-in gives. Use it in a unit test that calls a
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

`KeptOpenApiDocument.AssertServedAsync` checks that the OpenAPI document kept in the repository, from which the client's
types are generated, matches the one the API serves. If they differ, it updates the kept document and fails the test, so
the change shows in review.

```csharp
[Fact]
public async Task TheKeptApiDocumentIsTheOneTheApiServes() =>
    await KeptOpenApiDocument.AssertServedAsync(
        site.Client, Path.Combine(repositoryRoot, "openapi", "orders-api.json"), cancellationToken);
```

For a host that cannot start in a test, use `AssertMadeAsync`, which generates the document from an app that is built
but not started. For an API whose build writes the document to a file, use `AssertBuiltAsync`.
