using System.Net;
using System.Text.Json;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class JobBoardEndpointTests : IAsyncLifetime
{
    private const string Jobs = "/api/jobs";

    private readonly ApiSite _site = new(new ApiSiteOptions
    {
        Map = api => api.MapJobBoard("jobs", "admin"),
        Register = builder => builder.Services.AddSingleton<IJobBoard>(new FixedBoard()),
    });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task APersonWithTheRoleSeesEachJobWithItsTimeInMilliseconds()
    {
        using var response = await _site.ClientSignedInAs("ada", roles: ["admin"]).GetAsync(Jobs, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var answer = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        var job = Assert.Single(answer.RootElement.EnumerateArray());
        Assert.Equal("market-sweeper", job.GetProperty("name").GetString());
        Assert.Equal(1500, job.GetProperty("lastTookMilliseconds").GetDouble());
        Assert.Equal("Timeout: the market did not answer", job.GetProperty("lastError").GetString());
        Assert.Equal(3, job.GetProperty("passes").GetInt64());
    }

    [Fact]
    public async Task APersonWithoutTheRoleIsRefusedAndNoOneSignedInIsAskedToSignIn()
    {
        using var refused = await _site.ClientSignedInAs("bob", roles: ["reader"]).GetAsync(Jobs, Token);
        using var anonymous = await _site.Client.GetAsync(Jobs, Token);

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public void ABoardOpenToEveryoneIsRefused()
    {
        var app = WebApplication.CreateSlimBuilder();
        app.Services.AddSingleton<IJobBoard>(new FixedBoard());
        using var built = app.Build();

        Assert.Throws<ArgumentException>(() => built.MapJobBoard("jobs"));
    }

    [Fact]
    public void WithoutAJobBoardTheMappingSaysWhatToRegister()
    {
        using var built = WebApplication.CreateSlimBuilder().Build();

        var thrown = Assert.Throws<InvalidOperationException>(() => built.MapJobBoard("jobs", "admin"));

        Assert.Contains("AddHostingServices", thrown.Message, StringComparison.Ordinal);
    }

    private sealed class FixedBoard : IJobBoard
    {
        public IReadOnlyList<JobStatus> Snapshot() =>
        [
            new JobStatus
            {
                Name = "market-sweeper",
                Description = "Sweeps the market",
                Enabled = true,
                LastStarted = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero),
                LastTook = TimeSpan.FromSeconds(1.5),
                LastSucceeded = false,
                LastError = "Timeout: the market did not answer",
                Passes = 3,
                Failures = 1,
            },
        ];
    }
}
