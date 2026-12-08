using System.Net.Http.Json;
using System.Text.Json;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class TooManyRequestsDocumentationTests
{
    private const string ProblemReference = "#/components/schemas/ProblemDetails";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/api/declared")]
    [InlineData("/api/untyped")]
    public async Task ADeclared429SaysItCarriesRetryAfterAndAProblem(string path)
    {
        var document = await DocumentAsync(api =>
        {
            api.MapGet("declared", () => "declared").ProducesProblem(StatusCodes.Status429TooManyRequests);
            api.MapGet("untyped", () => "untyped").Produces(StatusCodes.Status429TooManyRequests);
        });

        AssertDocumented429(document, path);
    }

    [Fact]
    public async Task A429DeclaredWithoutAProblemWhereNoOperationDeclaresOneAddsTheProblemsSchema()
    {
        var document = await DocumentAsync(api => api.MapGet("untyped", () => "untyped").Produces(StatusCodes.Status429TooManyRequests));

        AssertDocumented429(document, "/api/untyped");
    }

    [Fact]
    public async Task TheProblemsSchemaIsReferencedByTheIdTheDocumentGivesIt()
    {
        var document = await DocumentAsync(
            api => api.MapGet("untyped", () => "untyped").Produces(StatusCodes.Status429TooManyRequests),
            options => options.CreateSchemaReferenceId = type => $"Shared{OpenApiOptions.CreateDefaultSchemaReferenceId(type)}");

        var problem = ResponsesOf(document, "/api/untyped").GetProperty("429").GetProperty("content").GetProperty("application/problem+json").GetProperty("schema");
        Assert.Equal("#/components/schemas/SharedProblemDetails", problem.GetProperty("$ref").GetString());
        Assert.True(document.GetProperty("components").GetProperty("schemas").TryGetProperty("SharedProblemDetails", out _));
    }

    [Fact]
    public async Task AnOperationThatDeclaresNo429IsLeftAsItIs()
    {
        var document = await DocumentAsync(api => api.MapGet("silent", () => "silent"));

        var responses = ResponsesOf(document, "/api/silent");
        Assert.True(responses.TryGetProperty("200", out _));
        Assert.False(responses.TryGetProperty("429", out _));
    }

    private static void AssertDocumented429(JsonElement document, string path)
    {
        var refused = ResponsesOf(document, path).GetProperty("429");
        Assert.Equal("integer", refused.GetProperty("headers").GetProperty("Retry-After").GetProperty("schema").GetProperty("type").GetString());
        var problem = refused.GetProperty("content").GetProperty("application/problem+json").GetProperty("schema");
        Assert.Equal(ProblemReference, problem.GetProperty("$ref").GetString());
        Assert.True(
            document.GetProperty("components").GetProperty("schemas").GetProperty("ProblemDetails").GetProperty("properties").TryGetProperty("status", out _));
    }

    private static JsonElement ResponsesOf(JsonElement document, string path) =>
        document.GetProperty("paths").GetProperty(path).GetProperty("get").GetProperty("responses");

    private static async Task<JsonElement> DocumentAsync(Action<RouteGroupBuilder> map, Action<OpenApiOptions>? configure = null)
    {
        await using var site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults(new WebPipeline { ServesClientFiles = false });
                app.MapOpenApi();
                map(app.MapGroup("api"));
            },
            register: builder => builder.Services.AddOpenApi(options =>
            {
                configure?.Invoke(options);
                options.AddTooManyRequestsDocumentation();
            }));
        await site.StartAsync(Token);
        return await site.Client.GetFromJsonAsync<JsonElement>("/openapi/v1.json", Token);
    }
}
