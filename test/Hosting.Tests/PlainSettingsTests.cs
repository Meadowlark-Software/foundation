using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class PlainSettingsTests
{
    private const string Section = "Shop";

    [Fact]
    public void EachKindOfValueIsReadAsTheConfigurationBinderReadsIt()
    {
        var configuration = Configuration(new()
        {
            ["Shop:Name"] = "Corner",
            ["shop:isopen"] = "true",
            ["Shop:Tills"] = "3",
            ["Shop:Stock"] = "5000000000",
            ["Shop:Closing"] = "00:20:00",
            ["Shop:Site"] = "https://shop.example",
            ["Shop:People:0"] = "Ada",
            ["Shop:People:1"] = "Grace",
        });

        var plain = PlainSettings.Bind<ShopSettings>(configuration, Section);
        var bound = configuration.GetSection(Section).Get<ShopSettings>();

        Assert.Equal(["Ada", "Grace"], plain.People);
        Assert.Equal(5_000_000_000, plain.Stock);
        Assert.Equal(TimeSpan.FromMinutes(20), plain.Closing);
        Assert.Equal(bound?.People, plain.People);
        Assert.Equal(bound, plain with { People = bound?.People ?? [] });
    }

    [Fact]
    public void AValueLeftOutKeepsItsDefault() =>
        Assert.Equal(new ShopSettings(), PlainSettings.Bind<ShopSettings>(Configuration([]), Section));

    [Fact]
    public void AnEmptyValueOfAnOptionalSettingIsNone() =>
        Assert.Null(PlainSettings.Bind<ShopSettings>(Configuration(new() { ["Shop:Closing"] = string.Empty }), Section).Closing);

    [Theory]
    [InlineData("Shop:Tills", "three")]
    [InlineData("Shop:Tills", "")]
    [InlineData("Shop:Tills", "99999999999")]
    [InlineData("Shop:IsOpen", "yes")]
    [InlineData("Shop:Closing", "soon")]
    public void AValueOfTheWrongKindStopsTheStartNamingItsKey(string key, string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => PlainSettings.Bind<ShopSettings>(Configuration(new() { [key] = value }), Section));

        Assert.Contains($"The value of {key} is not a valid", error.Message, StringComparison.Ordinal);
    }

    // The value may be a secret set under the wrong key.
    [Fact]
    public void TheMessageLeavesOutAWrongValue()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            PlainSettings.Bind<ShopSettings>(Configuration(new() { ["Shop:Tills"] = "a-secret" }), Section));

        Assert.DoesNotContain("a-secret", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASettingThatIsNotPlainIsRefusedInsteadOfIgnored()
    {
        var nested = Assert.Throws<NotSupportedException>(() => PlainSettings.Bind<NestedSettings>(Configuration([]), Section));
        var annotated = Assert.Throws<NotSupportedException>(() => PlainSettings.Bind<AnnotatedSettings>(Configuration([]), Section));

        Assert.Contains("NestedSettings.Shop", nested.Message, StringComparison.Ordinal);
        Assert.Contains("AnnotatedSettings.Tills has a data annotation", annotated.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AKeyNothingReadsIsAProblemUnlessItIsNamed()
    {
        var configuration = Configuration(new() { ["Shop:Tils"] = "3", ["Shop:tills"] = "3", ["Shop:Suppliers:Main"] = "Ada" });

        var check = new SettingsCheck(Section).RejectUnknownKeys<ShopSettings>(configuration, "Suppliers");

        Assert.Equal(["Shop:Tils is not a setting ShopSettings reads"], check.Problems);
    }

    // Binding reads only the keys under a list, so a single value, such as from Shop__People=Ada, had no effect.
    [Fact]
    public void ASingleValueForAListIsAProblemThatDoesNotRepeatIt()
    {
        var check = new SettingsCheck(Section).RejectUnknownKeys<ShopSettings>(Configuration(new() { ["Shop:people"] = "Ada" }));

        Assert.Equal(["Shop:people must be a list, such as Shop:people:0; it is a single value"], check.Problems);
    }

    [Fact]
    public void ReadingChecksWhatCodeChangedAndReportsEveryProblemAtOnce()
    {
        var configuration = Configuration(new() { ["Shop:Tils"] = "3", ["Shop:Suppliers:Main"] = "Ada" });

        var error = Assert.Throws<InvalidOperationException>(() =>
            PlainSettings.Read<CheckedShopSettings>(configuration, Section, shop => shop with { Tills = 0 }, "Suppliers"));

        Assert.Equal("The Shop settings are invalid: Shop:Tils is not a setting CheckedShopSettings reads; Shop:Tills must be at least 1.", error.Message);
    }

    [Fact]
    public void ReadingGivesSettingsThatPassTheirChecks() =>
        Assert.Equal(3, PlainSettings.Read<CheckedShopSettings>(Configuration(new() { ["Shop:Tills"] = "3" }), Section).Tills);

    // JSON's [] is read as an empty value.
    [Fact]
    public void AnEmptyValueForAListIsAnEmptyList() =>
        Assert.Empty(new SettingsCheck(Section).RejectUnknownKeys<ShopSettings>(Configuration(new() { ["Shop:People"] = string.Empty })).Problems);

    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private sealed record ShopSettings
    {
        public string Name { get; init; } = "Shop";

        public bool IsOpen { get; init; }

        public int Tills { get; init; } = 1;

        public long? Stock { get; init; }

        public TimeSpan? Closing { get; init; } = TimeSpan.FromHours(1);

        public Uri? Site { get; init; }

        public IReadOnlyList<string> People { get; init; } = [];
    }

    private sealed record CheckedShopSettings : ICheckedSettings
    {
        public int Tills { get; init; } = 1;

        public void Check(SettingsCheck check) => check.Require(Tills >= 1, nameof(Tills), "at least 1");
    }

    private sealed record NestedSettings
    {
        public ShopSettings Shop { get; init; } = new();
    }

    private sealed record AnnotatedSettings
    {
        [Range(1, 9)]
        public int Tills { get; init; } = 1;
    }
}
