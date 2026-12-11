using System.Net;
using System.Text;
using System.Text.Json;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Tests;

// A minimal endpoint and a controller have JSON options of their own, so each rule is checked on both.
public sealed class JsonSettingsTests
{
    private const string Minimal = "/api/minimal-parcels";
    private const string Controller = "/api/controller-parcels";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(Minimal)]
    [InlineData(Controller)]
    public async Task AnEnumIsReadAndWrittenByTheNameItHasInCode(string path)
    {
        await using var site = await StartAsync(web => web);

        var (status, body) = await PostAsync(site, path, """{ "state": "Shipped", "count": 2 }""");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("""{"state":"Shipped","count":2}""", body);
    }

    [Theory]
    [InlineData(Minimal)]
    [InlineData(Controller)]
    public async Task AnEnumsNamesFollowTheNamingTheServiceSets(string path)
    {
        await using var site = await StartAsync(web => web with { EnumNaming = JsonNamingPolicy.CamelCase });

        var (status, body) = await PostAsync(site, path, """{ "state": "shipped", "count": 2 }""");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("""{"state":"shipped","count":2}""", body);
    }

    [Theory]
    [InlineData(Minimal, """{ "state": "Shipped", "count": "2" }""")]
    [InlineData(Controller, """{ "state": "Shipped", "count": "2" }""")]
    [InlineData(Minimal, """{ "state": "Shipped" }""")]
    [InlineData(Controller, """{ "state": "Shipped" }""")]
    public async Task ANumberInAStringOrAMissingConstructorParameterIsRefused(string path, string body)
    {
        await using var site = await StartAsync(web => web);

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(site, path, body)).Status);
    }

    [Fact]
    public async Task TheDocumentListsAnEnumsNamesAsTheServiceWritesThem()
    {
        await using var site = await StartAsync(web => web with { EnumNaming = JsonNamingPolicy.CamelCase });

        using var document = JsonDocument.Parse(await site.Client.GetStringAsync("/openapi/v1.json", Token));

        var names = document.RootElement.GetProperty("components").GetProperty("schemas").GetProperty(nameof(ParcelState)).GetProperty("enum");
        Assert.Equal(["pending", "shipped"], names.EnumerateArray().Select(name => name.GetString()));
    }

    private static async Task<(HttpStatusCode Status, string Body)> PostAsync(LoopbackSite site, string path, string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await site.Client.PostAsync(path, content, Token);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    private static async Task<LoopbackSite> StartAsync(Func<WebDefaults, WebDefaults> defaults)
    {
        var site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults();
                app.MapPost(Minimal, (Parcel parcel) => TypedResults.Ok(parcel)).AllowAnonymous();
                app.MapControllers().AllowAnonymous();
                app.MapOpenApi().AllowAnonymous();
            },
            register: builder =>
            {
                builder.Services.AddOpenApi();
                builder.Services.AddControllers().AddApplicationPart(typeof(JsonSettingsTests).Assembly);
            },
            defaults: defaults);
        await site.StartAsync(Token);
        return site;
    }
}

[ApiController]
[Route("api/controller-parcels")]
public sealed class ParcelsController : ControllerBase
{
    [HttpPost]
    public ActionResult<Parcel> Post(Parcel parcel) => Ok(parcel);
}

public sealed record Parcel(ParcelState State, int Count);

public enum ParcelState
{
    Pending,
    Shipped,
}
