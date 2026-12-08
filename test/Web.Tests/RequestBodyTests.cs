using System.Net;
using System.Net.Http.Json;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class RequestBodyTests
{
    private const string Lines = "/api/lines";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ABodyWithEveryConstructorParameterIsRead()
    {
        await using var site = await StartAsync();

        using var response = await site.Client.PostAsJsonAsync(Lines, new { name = "Chaos Orb", price = 1.5m }, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new PriceLine(Name: "Chaos Orb", Price: 1.5m), await response.Content.ReadFromJsonAsync<PriceLine>(Token));
    }

    [Fact]
    public async Task ABodyLeavingOutAConstructorParameterIsRefusedNotDefaulted()
    {
        await using var site = await StartAsync();

        using var response = await site.Client.PostAsJsonAsync(Lines, new { name = "Chaos Orb" }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<LoopbackSite> StartAsync()
    {
        var site = WebSite.Create(app =>
        {
            app.UseWebDefaults();
            app.MapPost(Lines, (PriceLine line) => TypedResults.Ok(line)).AllowAnonymous();
        });
        await site.StartAsync(Token);
        return site;
    }

    internal sealed record PriceLine(string Name, decimal Price);
}
