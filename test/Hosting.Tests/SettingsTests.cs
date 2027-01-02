using System.ComponentModel.DataAnnotations;
using Meadowlark.Foundation.Hosting.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class SettingsTests
{
    [Fact]
    public void SettingsAreBoundFromTheirSectionKeepTheirDefaultsAndAreRegistered()
    {
        var builder = Builder(new() { ["Market:ScanIntervalMinutes"] = "10", ["Market:Locations:0:Name"] = "Jita" });

        var market = builder.AddSettings<MarketSettings>("Market");

        Assert.Equal(10, market.ScanIntervalMinutes);
        Assert.Equal(30, market.RequestsPerMinute);
        Assert.Equal("Jita", Assert.Single(market.Locations).Name);
        using var services = builder.Services.BuildServiceProvider();
        Assert.Same(market, services.GetRequiredService<MarketSettings>());
    }

    [Fact]
    public void ASectionLeftOutKeepsEveryDefault()
    {
        var market = Builder([]).AddSettings<MarketSettings>("Market");

        Assert.Equal(new MarketSettings().ScanIntervalMinutes, market.ScanIntervalMinutes);
        Assert.Empty(market.Locations);
    }

    [Fact]
    public void AValueSetInCodeWinsAndIsCheckedAsConfigurationWouldBe()
    {
        var builder = Builder(new() { ["Market:RequestsPerMinute"] = "20" });

        var market = builder.AddSettings<MarketSettings>("Market", settings => settings with { ScanIntervalMinutes = 15 });
        var refused = Assert.Throws<InvalidOperationException>(() =>
            Builder([]).AddSettings<MarketSettings>("Market", settings => settings with { ScanIntervalMinutes = 1 }));

        Assert.Equal(15, market.ScanIntervalMinutes);
        Assert.Equal(20, market.RequestsPerMinute);
        Assert.Contains("Market:ScanIntervalMinutes must be at least 5", refused.Message, StringComparison.Ordinal);
    }

    // Binding silently ignores a key no property reads, so a misspelled setting would have no effect.
    [Fact]
    public void AKeyNoSettingReadsAtAnyDepthStopsTheStartNamingIt()
    {
        var builder = Builder(new()
        {
            ["Market:ScanIntervalMinute"] = "10",
            ["Market:Locations:0:Nmae"] = "Jita",
            ["Market:Sweep:Pages"] = "3",
            ["Market:Limits:jita"] = "5",
        });

        var refused = Assert.Throws<InvalidOperationException>(() => builder.AddSettings<MarketSettings>("Market"));

        Assert.Contains("Market:Locations:0:Nmae is not a setting MarketSettings reads", refused.Message, StringComparison.Ordinal);
        Assert.Contains("Market:ScanIntervalMinute is not a setting", refused.Message, StringComparison.Ordinal);
        Assert.Contains("Market:Sweep:Pages is not a setting", refused.Message, StringComparison.Ordinal);

        // A dictionary accepts any key.
        Assert.DoesNotContain("jita", refused.Message, StringComparison.Ordinal);
    }

    // Binding reads only the keys under a list or a dictionary, so a single value had no effect.
    [Theory]
    [InlineData("Market:Locations", "Market:Locations must be a list, such as Market:Locations:0; it is a single value")]
    [InlineData("Market:Limits", "Market:Limits must be named values, such as Market:Limits:name; it is a single value")]
    public void ASingleValueForAListOrADictionaryStopsTheStart(string key, string expected)
    {
        var refused = Assert.Throws<InvalidOperationException>(() => Builder(new() { [key] = "Jita" }).AddSettings<MarketSettings>("Market"));

        Assert.Equal($"The Market settings are invalid: {expected}.", refused.Message);
    }

    [Fact]
    public void AnEmptyValueForAListIsAnEmptyList() =>
        Assert.Empty(Builder(new() { ["Market:Locations"] = string.Empty }).AddSettings<MarketSettings>("Market").Locations);

    [Fact]
    public void EveryWrongValueIsNamedByItsKeyInOneMessage()
    {
        var builder = Builder(new()
        {
            ["Market:ScanIntervalMinutes"] = "1",
            ["Market:RequestsPerMinute"] = "500",
            ["Market:Locations:0:Name"] = "Jita",
            ["Market:Locations:1:Name"] = string.Empty,
            ["Market:Sweep:MaxPages"] = "0",
        });

        var refused = Assert.Throws<InvalidOperationException>(() => builder.AddSettings<MarketSettings>("Market"));

        Assert.StartsWith("The Market settings are invalid: ", refused.Message, StringComparison.Ordinal);
        Assert.Contains("Market:ScanIntervalMinutes must be at least 5, because the source keeps orders for five minutes", refused.Message, StringComparison.Ordinal);
        Assert.Contains("Market:RequestsPerMinute: The field RequestsPerMinute must be between 1 and 60.", refused.Message, StringComparison.Ordinal);
        Assert.Contains("Market:Locations:1:Name must be set", refused.Message, StringComparison.Ordinal);
        Assert.Contains("Market:Sweep:MaxPages must be at least 1", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASettingsTypeIsAddedOnce()
    {
        var builder = Builder([]);
        builder.AddSettings<MarketSettings>("Market");

        Assert.Throws<InvalidOperationException>(() => builder.AddSettings<MarketSettings>("Market"));
    }

    [Fact]
    public void TheReaderReadsAndChecksASectionWithoutRegisteringIt()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Market:ScanIntervalMinutes"] = "10",
            ["Market:Locations:0:Name"] = "Jita",
        }).Build();

        var settings = SettingsReader.Read<MarketSettings>(configuration, "Market");

        Assert.Equal(10, settings.ScanIntervalMinutes);
        Assert.Equal("Jita", Assert.Single(settings.Locations).Name);
    }

    [Fact]
    public void TheReaderRefusesAKeyNoSettingReadsAndAWrongValueAsAddSettingsDoes()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Market:ScanIntervalMinute"] = "10",
            ["Market:Sweep:MaxPages"] = "0",
        }).Build();

        var refused = Assert.Throws<InvalidOperationException>(() => SettingsReader.Read<MarketSettings>(configuration, "Market"));

        Assert.StartsWith("The Market settings are invalid: ", refused.Message, StringComparison.Ordinal);
        Assert.Contains("Market:ScanIntervalMinute is not a setting MarketSettings reads", refused.Message, StringComparison.Ordinal);
        Assert.Contains("Market:Sweep:MaxPages must be at least 1", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SettingsMadeInCodeSayWhatIsWrongWithThemByKey()
    {
        var settings = new MarketSettings
        {
            ScanIntervalMinutes = 1,
            RequestsPerMinute = 0,
            Locations = [new Location { Name = "Jita" }, new Location()],
        };

        Assert.Equal(
            [
                "Market:RequestsPerMinute: The field RequestsPerMinute must be between 1 and 60.",
                "Market:ScanIntervalMinutes must be at least 5, because the source keeps orders for five minutes",
                "Market:Locations:1:Name must be set",
            ],
            SettingsReader.ProblemsOf(settings, "Market"));
        Assert.Empty(SettingsReader.ProblemsOf(new MarketSettings(), "Market"));
    }

    [Fact]
    public void ChecksOfSeveralSectionsNameEveryMistakeInEachAtOnce()
    {
        var configuration = Builder(new() { ["Market:Sweap:MaxPages"] = "2", ["Orders:Unread"] = "1" }).Configuration;
        var market = new SettingsCheck("Market").RejectUnknownKeys(configuration, typeof(MarketSettings)).Validate(new MarketSettings { ScanIntervalMinutes = 1 });
        var orders = new SettingsCheck("Orders").RejectUnknownKeys(configuration, typeof(SweepSettings));

        var refused = Assert.Throws<InvalidOperationException>(() => SettingsCheck.ThrowIfAny(market, orders, new SettingsCheck("Quiet")));

        Assert.Equal(
            "The Market and Orders settings are invalid: Market:Sweap is not a setting MarketSettings reads; "
            + "Market:ScanIntervalMinutes must be at least 5, because the source keeps orders for five minutes; "
            + "Orders:Unread is not a setting SweepSettings reads.",
            refused.Message);
    }

    [Fact]
    public void AKeyAnyOfSeveralReadersReadsIsKnownAndFollowedIntoTheReadersThatHaveIt()
    {
        var configuration = Builder(new() { ["Market:MaxPages"] = "2", ["Market:Sweep:MaxPages"] = "3", ["Market:Sweep:Pages"] = "4" }).Configuration;

        var check = new SettingsCheck("Market").RejectUnknownKeys(configuration, typeof(MarketSettings), typeof(SweepSettings));

        Assert.Equal(["Market:Sweep:Pages is not a setting MarketSettings or SweepSettings reads"], check.Problems);
    }

    [Fact]
    public void ProblemsReadEarlierDoNotChangeAsLaterChecksRun()
    {
        var check = new SettingsCheck("Market").Require(false, "MaxPages", "at least 1");
        var earlier = check.Problems;

        check.Require(false, "ScanIntervalMinutes", "at least 5");

        Assert.Equal(["Market:MaxPages must be at least 1"], earlier);
        Assert.Equal(2, check.Problems.Count);
    }

    [Fact]
    public void ChecksThatFoundNothingDoNotThrow()
    {
        SettingsCheck.ThrowIfAny(new SettingsCheck("Market").Validate(new MarketSettings()));
    }

    private static HostApplicationBuilder Builder(Dictionary<string, string?> settings)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        return builder;
    }

    internal sealed record MarketSettings : ICheckedSettings
    {
        public int ScanIntervalMinutes { get; init; } = 5;

        [Range(1, 60)]
        public int RequestsPerMinute { get; init; } = 30;

        public IReadOnlyList<Location> Locations { get; init; } = [];

        public SweepSettings? Sweep { get; init; }

        public Dictionary<string, int> Limits { get; init; } = [];

        public void Check(SettingsCheck check) =>
            check.Require(ScanIntervalMinutes >= 5, nameof(ScanIntervalMinutes), "at least 5, because the source keeps orders for five minutes")
                .Each(nameof(Locations), Locations)
                .Within(nameof(Sweep), Sweep);
    }

    internal sealed record Location : ICheckedSettings
    {
        public string Name { get; init; } = string.Empty;

        public void Check(SettingsCheck check) => check.Require(Name.Length > 0, nameof(Name), "set");
    }

    internal sealed record SweepSettings : ICheckedSettings
    {
        public int MaxPages { get; init; } = 10;

        public void Check(SettingsCheck check) => check.Require(MaxPages >= 1, nameof(MaxPages), "at least 1");
    }
}
