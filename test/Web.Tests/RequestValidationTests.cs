using System.ComponentModel.DataAnnotations;
using System.Net;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Validation;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class RequestValidationTests : IAsyncLifetime
{
    private readonly ApiSite _site = new(new ApiSiteOptions
    {
        Map = api =>
        {
            api.MapPost("orders", (NewOrder order) => TypedResults.Ok(order.Customer));
            api.MapPost("notes", (Note note) => TypedResults.Ok(note.Text));
            api.MapPost("menus", (Menu menu) => TypedResults.NoContent());
            api.MapPost("drafts", (Draft draft) => TypedResults.NoContent());
        },
    });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task ARequestThatKeepsItsTypesRulesReachesTheEndpoint()
    {
        using var response = await Post("/api/orders", new
        {
            customer = "Ada",
            email = "ada@example.com",
            items = new[] { new { name = "Tea", quantity = 2 } },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ARequestThatBreaksItsTypesRulesIsAnsweredWithACodeForEachFieldByItsJsonPath()
    {
        using var response = await Post("/api/orders", new
        {
            customer = string.Empty,
            email = "not an address",
            items = new[] { new { name = "Tea", quantity = 2 }, new { name = new string('x', 41), quantity = 0 } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Token);
        Assert.Equal(["required"], Errors(problem, "customer"));
        Assert.Equal(["notEmail"], Errors(problem, "email"));
        Assert.Equal(["tooLong"], Errors(problem, "items[1].name"));
        Assert.Equal(["outOfRange"], Errors(problem, "items[1].quantity"));
        Assert.Equal(4, problem?.Errors.Count);
    }

    // The values of a dictionary were not checked, so a request that broke their rules reached the endpoint.
    [Fact]
    public async Task ADictionarysValuesAreCheckedAndNamedByTheirKeysAsSent()
    {
        using var broken = await Post("/api/menus", new
        {
            lines = new Dictionary<string, object> { ["Tea"] = new { quantity = 2 }, ["Green.Tea"] = new { quantity = 0 } },
            byAisle = new Dictionary<string, object> { ["7"] = new[] { new { quantity = 2 }, new { quantity = 0 } } },
        });
        using var kept = await Post("/api/menus", new { lines = new Dictionary<string, object> { ["Tea"] = new { quantity = 2 } } });

        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
        var problem = await broken.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Token);
        Assert.Equal(["outOfRange"], Errors(problem, "lines[Green.Tea].quantity"));
        Assert.Equal(["outOfRange"], Errors(problem, "byAisle[7][1].quantity"));
        Assert.Equal(2, problem?.Errors.Count);
        Assert.Equal(HttpStatusCode.NoContent, kept.StatusCode);
    }

    [Fact]
    public async Task KeysWhoseFieldsGetOneNameAreAnsweredTogether()
    {
        using var response = await Post("/api/menus", new
        {
            lines = new Dictionary<string, object> { ["a].B"] = new { quantity = 0 }, ["a].b"] = new { quantity = 0 } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ATypesOwnCheckAndARuleWithItsOwnMessageGiveThoseAsCodes()
    {
        using var response = await Post("/api/notes", new { text = "short", due = "2026-12-01", reminder = "2026-12-02" });

        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Token);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["needsTenLetters"], Errors(problem, "text"));
        Assert.Equal(["afterDue"], Errors(problem, "reminder"));
    }

    [Fact]
    public async Task WhatIsMarkedToSkipValidationIsNotChecked()
    {
        using var skipped = await Post("/api/drafts", new { title = "Tea", note = new { text = "short" } });
        using var broken = await Post("/api/drafts", new { title = string.Empty, note = new { text = "short" } });

        Assert.Equal(HttpStatusCode.NoContent, skipped.StatusCode);
        var problem = await broken.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Token);
        Assert.Equal(["title"], problem?.Errors.Keys);
    }

    [Theory]
    [InlineData("abc", "tooShort")]
    [InlineData("abcdefghijk", "tooLong")]
    public void AStringLengthRuleSaysWhichWayTheTextIsWrong(string text, string code) =>
        Assert.Equal(code, RequestValidation.CodeOf(new StringLengthAttribute(10) { MinimumLength = 5 }, text));

    private static string[] Errors(HttpValidationProblemDetails? problem, string field) =>
        problem?.Errors.TryGetValue(field, out var codes) is true ? codes : [];

    private async Task<HttpResponseMessage> Post(string path, object body) =>
        await _site.ClientSignedInAs(key: "1").PostAsJsonAsync(path, body, Token);

    public sealed record NewOrder
    {
        [Required]
        [MinLength(1)]
        public string? Customer { get; init; }

        [EmailAddress]
        public string? Email { get; init; }

        public IReadOnlyList<OrderLine> Items { get; init; } = [];
    }

    public sealed record Menu
    {
        public IReadOnlyDictionary<string, OrderLine> Lines { get; init; } = new Dictionary<string, OrderLine>();

        public Dictionary<int, List<OrderLine>> ByAisle { get; init; } = [];
    }

    public sealed record OrderLine
    {
        [MaxLength(40)]
        public string Name { get; init; } = string.Empty;

        [Range(1, 100)]
        public int Quantity { get; init; }
    }

    public sealed record Note : IValidatableObject
    {
        [MinLength(10, ErrorMessage = "needsTenLetters")]
        public string Text { get; init; } = string.Empty;

        public DateOnly Due { get; init; }

        public DateOnly Reminder { get; init; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (Reminder > Due)
            {
                yield return new ValidationResult("afterDue", [nameof(Reminder)]);
            }
        }
    }

    private sealed record Draft([property: Required] string Title, [property: SkipValidation] Note Note);
}
