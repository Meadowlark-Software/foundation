using System.Net;
using System.Text;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class EdgeDefaultsTests
{
    private const string Things = "/api/things";
    private const string BodyLimit = "Kestrel:Limits:MaxRequestBodySize";
    private const string ConfiguredLimit = "100";
    private const long LimitSetInCode = 50;
    private const string OtherHost = "attacker.example";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnAnswerDoesNotSayWhatServesIt()
    {
        await using var site = Site();
        await site.StartAsync(Token);

        using var response = await site.Client.GetAsync(Things, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(response.Headers.Server);
    }

    [Fact]
    public async Task ABodyOverTheConfiguredLimitIsRefusedAndOneWithinItIsRead()
    {
        await using var site = Site(new Dictionary<string, string?> { [BodyLimit] = ConfiguredLimit });
        await site.StartAsync(Token);

        Assert.Equal(HttpStatusCode.NoContent, await StatusOfPostAsync(site, bytes: 100));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await StatusOfPostAsync(site, bytes: 101));
    }

    [Fact]
    public async Task TheBodyLimitIsAMegabyteUnlessSetAndALimitSetInCodeWins()
    {
        Assert.Equal(1024 * 1024, KestrelOf(new Dictionary<string, string?>()).Limits.MaxRequestBodySize);
        Assert.Equal(LimitSetInCode, KestrelOf(new Dictionary<string, string?> { [BodyLimit] = ConfiguredLimit }, LimitSetInCode).Limits.MaxRequestBodySize);
        Assert.False(KestrelOf(new Dictionary<string, string?> { ["Kestrel:AddServerHeader"] = "true" }).AddServerHeader);
    }

    [Fact]
    public void ABodyLimitBelowOneStopsTheStartNamingTheSetting()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => KestrelOf(new Dictionary<string, string?> { [BodyLimit] = "0" }));

        Assert.Contains(BodyLimit, failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("*")]
    [InlineData("")]
    [InlineData("app.example.com;*")]
    [InlineData("0.0.0.0")]
    [InlineData("[::]")]
    public async Task OutsideDevelopmentAnyHostStopsTheStartNamingTheSetting(string allowedHosts)
    {
        await using var site = Site(new Dictionary<string, string?> { ["AllowedHosts"] = allowedHosts });

        var failure = await Assert.ThrowsAsync<OptionsValidationException>(() => site.StartAsync(Token));

        Assert.Contains("AllowedHosts is '*', '0.0.0.0', or '[::]', or is not set, in the Production environment", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InDevelopmentAnyHostIsAllowed()
    {
        await using var site = Site(new Dictionary<string, string?> { ["AllowedHosts"] = "*" }, environment: "Development");
        await site.StartAsync(Token);

        using var response = await site.Client.GetAsync(Things, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task AWildcardOfSubdomainsNamesItsHostsAndStarts()
    {
        await using var site = Site(new Dictionary<string, string?> { ["AllowedHosts"] = "*.example.com;127.0.0.1" });
        await site.StartAsync(Token);

        using var response = await site.Client.GetAsync(Things, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ARequestForAHostNotAllowedIsRefused()
    {
        await using var site = Site();
        await site.StartAsync(Token);

        using var request = new HttpRequestMessage(HttpMethod.Get, Things);
        request.Headers.Host = OtherHost;
        using var response = await site.Client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static LoopbackSite Site(IReadOnlyDictionary<string, string?>? settings = null, string environment = "Production") =>
        WebSite.Create(
            app =>
            {
                app.UseProblemAnswers();
                app.MapGet(Things, () => TypedResults.NoContent());
                app.MapPost(Things, ([FromBody] string text) => TypedResults.NoContent());
            },
            environment,
            settings);

    private static async Task<HttpStatusCode> StatusOfPostAsync(LoopbackSite site, int bytes)
    {
        // A JSON string whose quotes count toward the body.
        using var content = new StringContent($"\"{new string('a', bytes - 2)}\"", Encoding.UTF8, "application/json");
        using var response = await site.Client.PostAsync(Things, content, Token);
        return response.StatusCode;
    }

    private static KestrelServerOptions KestrelOf(IReadOnlyDictionary<string, string?> settings, long? limitInCode = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddWebDefaults(web => limitInCode is { } limit ? web with { MaxRequestBodyBytes = limit } : web);
        using var services = builder.Services.BuildServiceProvider();
        return services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;
    }
}
