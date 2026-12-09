using System.Net;
using System.Text.Json;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class ServiceUnavailableTests : IAsyncLifetime
{
    private const string PricesUnavailable = "pricesUnavailable";

    private readonly LoopbackSite _site = WebSite.Create(
        app =>
        {
            app.UseWebDefaults(new WebPipeline { ServesClientFiles = false, ApiPrefix = "api" });
            var api = app.MapGroup("api");
            api.MapGet("unavailable", IResult () => throw new ServiceUnavailableException("The worker did not answer."));
            api.MapGet("prices", IResult () => throw new ServiceUnavailableException("The prices could not be read.")
            {
                Code = PricesUnavailable,
                RetryAfter = TimeSpan.FromSeconds(2.5),
            });
            api.MapGet("timed-out", IResult () => throw new TimeoutException("The bus's request timed out."));
            api.MapGet("broken", IResult () => throw new InvalidOperationException("A bug."));
        },
        defaults: web => web with { ServiceUnavailableExceptions = [typeof(TimeoutException)] });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task AServiceThatIsUnavailableIsAnswered503WithTheDefaultCodeAndNoRetryAfter()
    {
        using var answer = await _site.Client.GetAsync("/api/unavailable", Token);
        var problem = JsonElement.Parse(await answer.Content.ReadAsStringAsync(Token));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, answer.StatusCode);
        Assert.Equal("application/problem+json", answer.Content.Headers.ContentType?.MediaType);
        Assert.Equal(ServiceUnavailableException.ProblemCode, problem.GetProperty(Problems.CodeMember).GetString());
        Assert.Null(answer.Headers.RetryAfter);
        Assert.False(problem.TryGetProperty(Problems.RetryAfterSecondsMember, out _));
    }

    [Fact]
    public async Task AnUnavailableServicesCodeAndWaitAreAnsweredInTheProblemAndRetryAfterInWholeSeconds()
    {
        using var answer = await _site.Client.GetAsync("/api/prices", Token);
        var problem = JsonElement.Parse(await answer.Content.ReadAsStringAsync(Token));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, answer.StatusCode);
        Assert.Equal(PricesUnavailable, problem.GetProperty(Problems.CodeMember).GetString());
        Assert.Equal("3", answer.Headers.RetryAfter?.ToString());
        Assert.Equal(3, problem.GetProperty(Problems.RetryAfterSecondsMember).GetInt32());
    }

    [Fact]
    public async Task AnExceptionOfAListedTypeIsAnswered503AndLoggedAsAWarning()
    {
        using var answer = await _site.Client.GetAsync("/api/timed-out", Token);
        var problem = JsonElement.Parse(await answer.Content.ReadAsStringAsync(Token));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, answer.StatusCode);
        Assert.Equal(ServiceUnavailableException.ProblemCode, problem.GetProperty(Problems.CodeMember).GetString());
        var logged = Assert.Single(_site.Logs.GetSnapshot(), record => record.Category == typeof(ServiceUnavailableHandler).FullName);
        Assert.Equal(LogLevel.Warning, logged.Level);
        Assert.IsType<TimeoutException>(logged.Exception);
        Assert.Contains("/api/timed-out", logged.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnExceptionOfAnUnlistedTypeIsStillA500()
    {
        using var answer = await _site.Client.GetAsync("/api/broken", Token);

        Assert.Equal(HttpStatusCode.InternalServerError, answer.StatusCode);
    }

    [Fact]
    public void ATypeListedThatIsNotAnExceptionStopsTheStart()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());

        var error = Assert.Throws<InvalidOperationException>(() =>
            builder.AddWebDefaults(web => web with { ServiceUnavailableExceptions = [typeof(string)] }));

        Assert.Contains("System.String is not one", error.Message, StringComparison.Ordinal);
    }

    // Before, AddWebDefaults and AddPersonRoles each added the handler, so it ran twice for an exception it did not answer.
    [Fact]
    public void TheHandlerIsRegisteredOnceWithPersonRolesToo()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.AddWebDefaults();
        builder.AddPersonRoles<NoRoles>();

        Assert.Single(builder.Services, service => service.ServiceType == typeof(IExceptionHandler) && service.ImplementationType == typeof(ServiceUnavailableHandler));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void AnEmptyCodeIsRefused(string code) =>
        Assert.Throws<ArgumentException>(() => new ServiceUnavailableException { Code = code });

    [Fact]
    public void AWaitThatIsNotAboveZeroIsRefused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ServiceUnavailableException { RetryAfter = TimeSpan.Zero });

    /// <summary>Roles no one has.</summary>
    private sealed class NoRoles : IPersonRoles
    {
        public ValueTask<IReadOnlyCollection<string>> RolesOfAsync(string person, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyCollection<string>>([]);
    }
}
