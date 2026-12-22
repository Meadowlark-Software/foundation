using System.IO.Compression;
using System.Net;
using System.Text.Json;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class ApiCompressionTests
{
    private const string Prices = "/api/prices";
    private const string KeptPrices = "/api/kept-prices";
    private const string Text = "/api/text";
    private const string Secret = "/api/secret";

    private static readonly int[] PriceList = [.. Enumerable.Range(0, 500)];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnApiAnswerOfJsonIsCompressedWithTheEncodingTheBrowserAccepts()
    {
        await using var site = await StartAsync(compress: true);

        using var brotli = await GetAsync(site, Prices, "br");
        using var gzip = await GetAsync(site, Prices, "gzip");

        Assert.Equal("br", Assert.Single(brotli.Content.Headers.ContentEncoding));
        Assert.Equal("gzip", Assert.Single(gzip.Content.Headers.ContentEncoding));
        Assert.Equal(PriceList, await ReadAsync<int[]>(gzip));
    }

    [Fact]
    public async Task AnApiProblemIsCompressedToo()
    {
        await using var site = await StartAsync(compress: true);

        using var missing = await GetAsync(site, "/api/missing", "gzip");

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);
        Assert.Equal("gzip", Assert.Single(missing.Content.Headers.ContentEncoding));
        Assert.Equal(404, (await ReadAsync<JsonElement>(missing)).GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task AKeptAnswerIsCompressedForEachRequestAsItAccepts()
    {
        await using var site = await StartAsync(compress: true);

        using var first = await GetAsync(site, KeptPrices, "gzip");
        using var kept = await GetAsync(site, KeptPrices, "br");
        using var plain = await GetAsync(site, KeptPrices, acceptEncoding: null);

        Assert.Equal("gzip", Assert.Single(first.Content.Headers.ContentEncoding));
        Assert.Equal("br", Assert.Single(kept.Content.Headers.ContentEncoding));
        Assert.Empty(plain.Content.Headers.ContentEncoding);
        Assert.Equal(PriceList, JsonSerializer.Deserialize<int[]>(await plain.Content.ReadAsStringAsync(Token)));
    }

    [Fact]
    public async Task AnApiAnswerThatIsNotJsonIsNotCompressed()
    {
        await using var site = await StartAsync(compress: true);

        using var text = await GetAsync(site, Text, "gzip");

        Assert.Empty(text.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task UnlessTheServiceAsksNoApiAnswerIsCompressed()
    {
        await using var site = await StartAsync(compress: false);

        using var prices = await GetAsync(site, Prices, "br");

        Assert.Empty(prices.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task OverHttpsAnApiAnswerIsCompressedUnlessItsEndpointSaysNotTo()
    {
        await using var site = WebSite.Create(app =>
        {
            // Stands in for forwarded headers that say the request reached the proxy over HTTPS.
            app.Use((context, next) =>
            {
                context.Request.Scheme = "https";
                return next(context);
            });
            app.UseWebDefaults(new WebPipeline { ServesClientFiles = false, ApiPrefix = "api", CompressApi = true });
            app.MapGet(Prices, () => TypedResults.Ok(PriceList)).AllowAnonymous();
            app.MapGet(Secret, (HttpContext context) =>
            {
                context.Features.GetRequiredFeature<IHttpsCompressionFeature>().Mode = HttpsCompressionMode.DoNotCompress;
                return TypedResults.Ok(PriceList);
            }).AllowAnonymous();
        });
        await site.StartAsync(Token);

        using var prices = await GetAsync(site, Prices, "gzip");
        using var secret = await GetAsync(site, Secret, "gzip");

        Assert.Equal("gzip", Assert.Single(prices.Content.Headers.ContentEncoding));
        Assert.Empty(secret.Content.Headers.ContentEncoding);
    }

    [Fact]
    public void CompressingTheApiAfterRoutingWhereTheOutputCacheCouldKeepItsAnswersIsRefused()
    {
        var refusal = Assert.Throws<InvalidOperationException>(() => WebSite.Create(app =>
        {
            app.UseRouting();
            app.UseApiCompression("api");
        }));

        Assert.Contains("must precede UseRouting", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompressingTheApiWithoutItsPrefixIsRefused()
    {
        var refusal = Assert.Throws<ArgumentException>(() =>
            WebSite.Create(app => app.UseWebDefaults(new WebPipeline { ServesClientFiles = false, ApiPrefix = null, CompressApi = true })));

        Assert.Contains("ApiPrefix", refusal.Message, StringComparison.Ordinal);
    }

    private static async Task<LoopbackSite> StartAsync(bool compress)
    {
        var site = WebSite.Create(app =>
        {
            app.UseWebDefaults(new WebPipeline { ServesClientFiles = false, ApiPrefix = "api", CompressApi = compress });
            app.MapGet(Prices, () => TypedResults.Ok(PriceList)).AllowAnonymous();
            app.MapGet(KeptPrices, () => TypedResults.Ok(PriceList)).AllowAnonymous().CacheAnswers(TimeSpan.FromMinutes(5));
            app.MapGet(Text, () => TypedResults.Text(new string('a', 2000))).AllowAnonymous();
        });
        await site.StartAsync(Token);
        return site;
    }

    private static async Task<HttpResponseMessage> GetAsync(LoopbackSite site, string path, string? acceptEncoding)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (acceptEncoding is not null)
        {
            request.Headers.AcceptEncoding.ParseAdd(acceptEncoding);
        }

        return await site.Client.SendAsync(request, Token);
    }

    private static async Task<T?> ReadAsync<T>(HttpResponseMessage gzipped)
    {
        await using var body = new GZipStream(await gzipped.Content.ReadAsStreamAsync(Token), CompressionMode.Decompress);
        return await JsonSerializer.DeserializeAsync<T>(body, JsonSerializerOptions.Web, Token);
    }
}
