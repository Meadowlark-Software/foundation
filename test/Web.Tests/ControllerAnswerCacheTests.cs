using System.Net;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class ControllerAnswerCacheTests : IAsyncLifetime
{
    private readonly LoopbackSite _site = WebSite.Create(
        app =>
        {
            app.UseWebDefaults(new WebPipeline { ServesClientFiles = false, ApiPrefix = "api" });
            app.MapControllers().CacheAnswers(TimeSpan.FromMinutes(5));
        },
        register: builder =>
        {
            builder.Services.AddSingleton<AnswerCount>();
            builder.Services.AddControllers().AddApplicationPart(typeof(ControllerAnswerCacheTests).Assembly);
        });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task AControllersAnswerIsKeptAndReplayedWithItsCacheControl()
    {
        using var first = await _site.Client.GetAsync("/api/counted", Token);
        using var second = await _site.Client.GetAsync("/api/counted", Token);

        Assert.Equal("public, max-age=300", first.Headers.CacheControl?.ToString());
        Assert.Equal("public, max-age=300", second.Headers.CacheControl?.ToString());
        Assert.Equal(await first.Content.ReadAsStringAsync(Token), await second.Content.ReadAsStringAsync(Token));
    }

    // Before, any controller result that said no status, as a file's does, was taken for a failure: the browser was told
    // not to keep a file the server kept.
    [Fact]
    public async Task AControllersFileIsKeptAndTheBrowserToldItMayKeepIt()
    {
        using var file = await _site.Client.GetAsync("/api/counted/file", Token);

        Assert.Equal("public, max-age=300", file.Headers.NonValidated["Cache-Control"].ToString());
    }

    [Fact]
    public async Task AControllersRedirectIsNotKeptPublicly()
    {
        using var redirect = await _site.ClientKeepingCookies().GetAsync("/api/counted/elsewhere", Token);

        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        Assert.NotEqual(true, redirect.Headers.CacheControl?.Public);
    }

    [Fact]
    public async Task AControllersAnswerThatIsNot200IsNotKeptPublicly()
    {
        using var missing = await _site.Client.GetAsync("/api/counted/missing", Token);

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.NotEqual(true, missing.Headers.CacheControl?.Public);
    }
}

/// <summary>Counts its answers, so a kept one shows as the same count.</summary>
[ApiController]
[Route("api/counted")]
public sealed class CountedController : ControllerBase
{
    private readonly AnswerCount _answers;

    public CountedController(AnswerCount answers)
    {
        _answers = answers;
    }

    [HttpGet]
    public int Get() => _answers.Next();

    [HttpGet("missing")]
    public IActionResult Missing() => NotFound();

    [HttpGet("file")]
    public IActionResult Download() => File("counted"u8.ToArray(), "text/plain");

    [HttpGet("elsewhere")]
    public IActionResult Elsewhere() => Redirect("/api/counted");
}

/// <summary>How many answers a controller has given.</summary>
public sealed class AnswerCount
{
    private int _answers;

    public int Next() => Interlocked.Increment(ref _answers);
}
