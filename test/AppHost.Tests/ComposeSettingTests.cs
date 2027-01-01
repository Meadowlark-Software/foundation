using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ComposeSettingTests
{
    private const string Api = "orders-api";
    private const string Environment = "orders-env";
    private const string Variable = "Flags__Export";
    private const string Setting = "FLAGS_EXPORT";

    [Fact]
    public async Task TheServersSettingsFileGivesTheValueAndTheDefaultStandsInForAMissingLine()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).WithComposeSetting(Variable, Setting, "Enabled").WithComposeSetting("People", "PEOPLE");
        });

        var api = ComposeService(files["docker-compose.yaml"], Api);
        Assert.Contains("Flags__Export: \"${FLAGS_EXPORT:-Enabled}\"", api, StringComparison.Ordinal);
        Assert.Contains("People: \"${PEOPLE:-}\"", api, StringComparison.Ordinal);
        Assert.DoesNotContain(Setting, files[".env"], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("flags_export", "")]
    [InlineData("FLAGS-EXPORT", "")]
    [InlineData(Setting, "a}b")]
    [InlineData(Setting, "$HOME")]
    public void WhatComposeWouldReadAsSomethingElseIsRefused(string setting, string defaultValue)
    {
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject);

        Assert.Throws<ArgumentException>(() => api.WithComposeSetting(Variable, setting, defaultValue));
    }
}
