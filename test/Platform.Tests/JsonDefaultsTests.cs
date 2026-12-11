using System.Text.Json;

namespace Meadowlark.Foundation.Platform.Tests;

public sealed class JsonDefaultsTests
{
    [Fact]
    public void ARecordWhoseJsonLeavesOutAConstructorParameterIsRefused() =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Line>("""{ "name": "tea" }""", JsonDefaults.Options));

    [Fact]
    public void ANumberIsReadOnlyFromANumber()
    {
        Assert.Equal(new Line("tea", 3), JsonSerializer.Deserialize<Line>("""{ "Name": "tea", "count": 3 }""", JsonDefaults.Options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Line>("""{ "name": "tea", "count": "3" }""", JsonDefaults.Options));
    }

    [Fact]
    public void AnEnumIsWrittenAndReadByName()
    {
        Assert.Equal("\"Shipped\"", JsonSerializer.Serialize(Stage.Shipped, JsonDefaults.Options));
        Assert.Equal(Stage.Shipped, JsonSerializer.Deserialize<Stage>("\"Shipped\"", JsonDefaults.Options));
    }

    [Fact]
    public void TheSharedOptionsCannotBeChanged() =>
        Assert.Throws<InvalidOperationException>(() => JsonDefaults.Options.WriteIndented = true);

    [Fact]
    public void ApplyingThemToOptionsOfYourOwnSetsTheSameRules()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };

        JsonDefaults.Apply(options);

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Line>("""{ "name": "tea", "count": "3" }""", options));
    }

    [Fact]
    public void AnEnumsNamesFollowTheNamingGiven()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        JsonDefaults.Apply(options, JsonNamingPolicy.CamelCase);

        Assert.Equal("\"shipped\"", JsonSerializer.Serialize(Stage.Shipped, options));
        Assert.Equal(Stage.Shipped, JsonSerializer.Deserialize<Stage>("\"shipped\"", options));
    }

    public sealed record Line(string Name, int Count);

    public enum Stage
    {
        Pending,
        Shipped,
    }
}
