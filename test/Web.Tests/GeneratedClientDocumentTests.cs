using System.Text.Json;
using System.Text.Json.Serialization;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class GeneratedClientDocumentTests : IAsyncLifetime
{
    private const string Title = "Orders API";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "foundation-tests", Guid.NewGuid().ToString("N"));

    private readonly LoopbackSite _site = WebSite.Create(
        app =>
        {
            app.UseWebDefaults(new WebPipeline { ServesClientFiles = false, ApiPrefix = "api" });
            app.MapOpenApi();
            app.MapGroup("api").MapPost("orders", (Order order) => TypedResults.Ok(order));
        },
        register: builder => builder.Services.AddOpenApi(options => options.FitForGeneratedClients(Title)));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string KeptPath => Path.Combine(_folder, "openapi", "orders-api.json");

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public async ValueTask DisposeAsync()
    {
        await _site.DisposeAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task ADocumentFitForGeneratedClientsHasTheTitleGivenAndNoServers()
    {
        var document = await DocumentAsync();

        Assert.Equal(Title, document.GetProperty("info").GetProperty("title").GetString());
        Assert.False(document.TryGetProperty("servers", out _));
    }

    [Theory]
    [InlineData("quantity", new[] { "integer" })]
    [InlineData("price", new[] { "number" })]
    [InlineData("discount", new[] { "null", "number" })]
    public async Task ANumberIsDocumentedAsANumberNotAsAString(string property, string[] types)
    {
        var schema = OrderSchema(await DocumentAsync()).GetProperty("properties").GetProperty(property);

        Assert.Equal(types, TypesOf(schema));
        Assert.False(schema.TryGetProperty("pattern", out _));
    }

    [Fact]
    public async Task AnEnumIsDocumentedAndWrittenByName()
    {
        var document = await DocumentAsync();
        using var answer = await _site.Client.PostAsJsonAsync(
            "/api/orders", new { reference = "A-1", quantity = 1, price = 2.5m, discount = (decimal?)null, note = (string?)null, lines = Array.Empty<string>(), state = "Shipped" }, Token);

        var names = document.GetProperty("components").GetProperty("schemas").GetProperty("OrderState").GetProperty("enum");
        Assert.Equal(["Pending", "Shipped"], names.EnumerateArray().Select(name => name.GetString()));
        Assert.Equal("Shipped", (await answer.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("state").GetString());
    }

    [Fact]
    public async Task ANumberSentAsAStringIsRefused()
    {
        using var answer = await _site.Client.PostAsJsonAsync(
            "/api/orders", new { reference = "A-1", quantity = "1", price = 2.5m, discount = (decimal?)null, note = (string?)null, lines = Array.Empty<string>() }, Token);

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, answer.StatusCode);
    }

    // ASP.NET requires each constructor parameter without a default, as the web defaults read them; the fit adds those
    // with a default that cannot be null, which the API always writes, but not one it may leave out, such as Priority.
    [Fact]
    public async Task APropertyThatCannotBeNullIsRequiredEvenWithADefaultAndANullableOneWithADefaultIsNot()
    {
        var required = OrderSchema(await DocumentAsync()).GetProperty("required").EnumerateArray().Select(name => name.GetString()).Order(StringComparer.Ordinal);

        Assert.Equal(["discount", "lines", "note", "price", "quantity", "reference", "rush", "state"], required);
    }

    [Fact]
    public async Task TheDocumentIsWrittenWhereNoneWasKeptAndTheCheckFails()
    {
        var changed = await Assert.ThrowsAsync<OpenApiDocumentChangedException>(() => KeptOpenApiDocument.AssertServedAsync(_site.Client, KeptPath, Token));

        Assert.Equal(KeptPath, changed.Path);
        Assert.Contains("No OpenAPI document was kept", changed.Message, StringComparison.Ordinal);
        Assert.Equal(Title, JsonElement.Parse(await File.ReadAllTextAsync(KeptPath, Token)).GetProperty("info").GetProperty("title").GetString());
    }

    [Fact]
    public async Task AKeptDocumentThatDiffersIsWrittenAgainAndTheCheckFailsOnceThenPasses()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(KeptPath)!); // ! as KeptPath is a file in a folder
        await File.WriteAllTextAsync(KeptPath, "{}\n", Token);

        var changed = await Assert.ThrowsAsync<OpenApiDocumentChangedException>(() => KeptOpenApiDocument.AssertServedAsync(_site.Client, KeptPath, Token));
        await KeptOpenApiDocument.AssertServedAsync(_site.Client, KeptPath, Token);

        Assert.Contains("written again", changed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AKeptDocumentWithWindowsLineEndingsStillMatches()
    {
        await Assert.ThrowsAsync<OpenApiDocumentChangedException>(() => KeptOpenApiDocument.AssertServedAsync(_site.Client, KeptPath, Token));
        await File.WriteAllTextAsync(KeptPath, (await File.ReadAllTextAsync(KeptPath, Token)).ReplaceLineEndings("\r\n"), Token);

        await KeptOpenApiDocument.AssertServedAsync(_site.Client, KeptPath, Token);
    }

    [Fact]
    public async Task TheDocumentMadeFromTheAppsServicesIsTheOneItServes()
    {
        await Assert.ThrowsAsync<OpenApiDocumentChangedException>(() => KeptOpenApiDocument.AssertServedAsync(_site.Client, KeptPath, Token));

        await KeptOpenApiDocument.AssertMadeAsync(_site.Services, KeptPath, Token);
    }

    [Fact]
    public async Task ADocumentTheBuildWroteIsKeptAndTheCheckFailsOnceThenPasses()
    {
        Directory.CreateDirectory(_folder);
        var built = Path.Combine(_folder, "built.json");
        await File.WriteAllTextAsync(built, "{\r\n}", Token);

        var changed = await Assert.ThrowsAsync<OpenApiDocumentChangedException>(() => KeptOpenApiDocument.AssertBuiltAsync(built, KeptPath, Token));
        await KeptOpenApiDocument.AssertBuiltAsync(built, KeptPath, Token);

        Assert.Equal(KeptPath, changed.Path);
        Assert.Equal("{\n}\n", await File.ReadAllTextAsync(KeptPath, Token));
    }

    [Fact]
    public async Task ADocumentTheBuildDidNotWriteIsNamedAndNothingIsKept()
    {
        var built = Path.Combine(_folder, "built.json");

        var missing = await Assert.ThrowsAsync<FileNotFoundException>(() => KeptOpenApiDocument.AssertBuiltAsync(built, KeptPath, Token));

        Assert.Equal(built, missing.FileName);
        Assert.False(File.Exists(KeptPath));
    }

    private static JsonElement OrderSchema(JsonElement document) =>
        document.GetProperty("components").GetProperty("schemas").GetProperty(nameof(Order));

    private static string[] TypesOf(JsonElement schema) =>
        schema.GetProperty("type") is { ValueKind: JsonValueKind.Array } types
            ? [.. types.EnumerateArray().Select(type => type.GetString() ?? string.Empty).Order(StringComparer.Ordinal)]
            : [schema.GetProperty("type").GetString() ?? string.Empty];

    private async Task<JsonElement> DocumentAsync() => await _site.Client.GetFromJsonAsync<JsonElement>("/openapi/v1.json", Token);

    // As a client sends it: its default would otherwise make Rush look optional.
    internal sealed record Order(
        string Reference,
        int Quantity,
        decimal Price,
        decimal? Discount,
        string? Note,
        IReadOnlyList<string> Lines,
        bool Rush = false,
        string? Coupon = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Priority = 0,
        OrderState State = OrderState.Pending);

    internal enum OrderState
    {
        Pending,
        Shipped,
    }
}
