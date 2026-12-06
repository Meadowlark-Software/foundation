using System.Net;
using System.Text.Json;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class ProblemAnswersTests : IAsyncLifetime
{
    private const string ProblemType = "application/problem+json";

    private readonly LoopbackSite _site = WebSite.Create(app =>
    {
        app.UseSecurityHeaders(SecurityHeaders.SameOriginPolicy);
        app.UseProblemAnswers();
        app.UseCrossSiteProtection();
        app.UseRouting();
        app.MapGet("/api/broken", string () => throw new InvalidOperationException("The connection string is secret."));
        app.MapGet("/api/too-large", string () => throw new BadHttpRequestException("Too large.", StatusCodes.Status413PayloadTooLarge));
        app.MapPost("/api/orders/shipped", () => Problems.Failed(StatusCodes.Status409Conflict, "orderShipped"));
        app.MapPost("/api/orders", () => Problems.Invalid(("email", "taken"), ("items[0].name", "required"), ("email", "tooLong")));
        app.MapPost("/api/legacy", () => TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["Customer.EmailAddress"] = ["taken"],
            ["Items[2].Name"] = ["required"],
        }));
        app.MapGet("/api/slow", string () => throw new TimeoutException("The worker did not answer."));
        app.MapClientPages("api");
    },
    register: builder => builder.Services.AddExceptionHandler<TimeoutAnswer>());

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task AnUncaughtExceptionIsA500ProblemWithItsTraceButNotItsMessage()
    {
        using var response = await _site.Client.GetAsync("/api/broken", Token);
        var (problem, text) = await ProblemOfAsync(response);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(500, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("secret", text, StringComparison.Ordinal);
        Assert.Equal(SecurityHeaders.SameOriginPolicy, response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains(_site.Logs.GetSnapshot(), logged => logged.Level == LogLevel.Error && logged.Message.Contains("unhandled exception", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ABadRequestKeepsItsOwnStatus()
    {
        using var response = await _site.Client.GetAsync("/api/too-large", Token);
        var (problem, _) = await ProblemOfAsync(response);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal(413, problem.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task AServicesOwnExceptionHandlerThatSetsOnlyAStatusGetsAProblem()
    {
        using var response = await _site.Client.GetAsync("/api/slow", Token);
        var (problem, text) = await ProblemOfAsync(response);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(503, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("worker", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnErrorStatusWithNoBodyGetsAProblem()
    {
        using var response = await _site.Client.GetAsync("/api/nothing-here", Token);
        var (problem, _) = await ProblemOfAsync(response);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(404, problem.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task TheCrossSiteGuardsRefusalIsAProblem()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/orders");
        request.Headers.Add("Sec-Fetch-Site", "cross-site");
        using var response = await _site.Client.SendAsync(request, Token);
        var (problem, _) = await ProblemOfAsync(response);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(403, problem.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task AnExpectedFailureCarriesItsCode()
    {
        using var response = await _site.Client.PostAsync("/api/orders/shipped", null, Token);
        var (problem, _) = await ProblemOfAsync(response);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("orderShipped", problem.GetProperty(Problems.CodeMember).GetString());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task AnInvalidRequestNamesTheCodesOfEachField()
    {
        using var response = await _site.Client.PostAsync("/api/orders", null, Token);
        var (problem, _) = await ProblemOfAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            new Dictionary<string, string[]> { ["email"] = ["taken", "tooLong"], ["items[0].name"] = ["required"] },
            ErrorsOf(problem));
    }

    [Fact]
    public async Task FieldsNamedAsInCSharpAreNamedAsInTheJson()
    {
        using var response = await _site.Client.PostAsync("/api/legacy", null, Token);
        var (problem, _) = await ProblemOfAsync(response);

        Assert.Equal(
            new Dictionary<string, string[]> { ["customer.emailAddress"] = ["taken"], ["items[2].name"] = ["required"] },
            ErrorsOf(problem));
    }

    private static Dictionary<string, string[]> ErrorsOf(JsonElement problem) =>
        problem.GetProperty("errors").EnumerateObject().ToDictionary(
            field => field.Name,
            field => field.Value.EnumerateArray().Select(code => code.GetString() ?? string.Empty).ToArray(),
            StringComparer.Ordinal);

    private static async Task<(JsonElement Problem, string Text)> ProblemOfAsync(HttpResponseMessage response)
    {
        Assert.Equal(ProblemType, response.Content.Headers.ContentType?.MediaType);
        var text = await response.Content.ReadAsStringAsync(Token);
        return (JsonElement.Parse(text), text);
    }

    /// <summary>A service's own handler, which answers a worker that did not answer with a bare 503.</summary>
    private sealed class TimeoutAnswer : IExceptionHandler
    {
        public ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            if (exception is not TimeoutException)
            {
                return ValueTask.FromResult(false);
            }

            httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return ValueTask.FromResult(true);
        }
    }
}
