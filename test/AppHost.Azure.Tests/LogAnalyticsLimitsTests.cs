using Aspire.Hosting;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

public sealed class LogAnalyticsLimitsTests
{
    private const string Environment = "orders-env";
    private const string EnvironmentBicep = $"{Environment}/{Environment}.bicep";
    private const int PolicyRetentionInDays = 30;
    private const double DailyCapInGb = 0.15;

    [Fact]
    public async Task PublishedTheWorkspaceKeepsLogsForTheDaysGivenAndStopsAtTheDailyCap()
    {
        var files = await Model.PublishAsync(builder =>
            builder.AddAzureContainerAppEnvironment(Environment).WithLogAnalyticsLimits(PolicyRetentionInDays, DailyCapInGb));

        var environment = Squeezed(files[EnvironmentBicep]);
        Assert.Contains("Microsoft.OperationalInsights/workspaces", environment, StringComparison.Ordinal);
        Assert.Contains("retentionInDays:30", environment, StringComparison.Ordinal);
        Assert.Contains("workspaceCapping:{dailyQuotaGb:json('0.15')}", environment, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CalledTwiceTheLastCallsFiguresApply()
    {
        var files = await Model.PublishAsync(builder => builder
            .AddAzureContainerAppEnvironment(Environment)
            .WithLogAnalyticsLimits(PolicyRetentionInDays, DailyCapInGb)
            .WithLogAnalyticsLimits(90, 1));

        var environment = Squeezed(files[EnvironmentBicep]);
        Assert.Contains("retentionInDays:90", environment, StringComparison.Ordinal);
        Assert.Contains("dailyQuotaGb:1", environment, StringComparison.Ordinal);
        Assert.DoesNotContain("retentionInDays:30", environment, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedWithAWorkspaceOfItsOwnTheEnvironmentIsRefused()
    {
        // The limits would otherwise be dropped without a word, and the bill and the retention left as Azure's defaults.
        var refused = await Assert.ThrowsAnyAsync<Exception>(() => Model.PublishAsync(builder =>
        {
            var workspace = builder.AddAzureLogAnalyticsWorkspace("orders-logs");
            builder.AddAzureContainerAppEnvironment(Environment)
                .WithAzureLogAnalyticsWorkspace(workspace)
                .WithLogAnalyticsLimits(PolicyRetentionInDays, DailyCapInGb);
        }));

        Assert.Contains($"The environment '{Environment}' makes no Log Analytics workspace of its own", Messages(refused), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(29, DailyCapInGb)]
    [InlineData(731, DailyCapInGb)]
    [InlineData(PolicyRetentionInDays, 0)]
    [InlineData(PolicyRetentionInDays, double.NaN)]
    public void FiguresAzureWouldRefuseAreRefusedOnTheFirstRun(int retentionInDays, double dailyCapInGb)
    {
        var environment = Model.CreateBuilder().AddAzureContainerAppEnvironment(Environment);

        Assert.Throws<ArgumentOutOfRangeException>(() => environment.WithLogAnalyticsLimits(retentionInDays, dailyCapInGb));
    }

    [Fact]
    public async Task GivenLimitsWithNoCapTheWorkspaceKeepsLogsForTheDaysGivenWithNoCap()
    {
        var files = await Model.PublishAsync(builder =>
            builder.AddAzureContainerAppEnvironment(Environment).WithLogAnalyticsLimits(new LogAnalyticsLimits { RetentionInDays = 90 }));

        var environment = Squeezed(files[EnvironmentBicep]);
        Assert.Contains("retentionInDays:90", environment, StringComparison.Ordinal);
        Assert.Contains("workspaceCapping:{dailyQuotaGb:-1}", environment, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALaterCallWithNoCapTakesAwayAnEarlierCallsCap()
    {
        var files = await Model.PublishAsync(builder => builder
            .AddAzureContainerAppEnvironment(Environment)
            .WithLogAnalyticsLimits(PolicyRetentionInDays, DailyCapInGb)
            .WithLogAnalyticsLimits(new LogAnalyticsLimits()));

        Assert.Contains("workspaceCapping:{dailyQuotaGb:-1}", Squeezed(files[EnvironmentBicep]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenLimitsWithACapTheWorkspaceStopsAtIt()
    {
        var files = await Model.PublishAsync(builder =>
            builder.AddAzureContainerAppEnvironment(Environment).WithLogAnalyticsLimits(new LogAnalyticsLimits { DailyCapInGb = DailyCapInGb }));

        var environment = Squeezed(files[EnvironmentBicep]);
        Assert.Contains("retentionInDays:30", environment, StringComparison.Ordinal);
        Assert.Contains("workspaceCapping:{dailyQuotaGb:json('0.15')}", environment, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(29, null)]
    [InlineData(731, null)]
    [InlineData(PolicyRetentionInDays, 0.0)]
    [InlineData(PolicyRetentionInDays, double.NaN)]
    public void LimitsAzureWouldRefuseAreRefusedOnTheFirstRun(int retentionInDays, double? dailyCapInGb)
    {
        var environment = Model.CreateBuilder().AddAzureContainerAppEnvironment(Environment);

        Assert.Throws<ArgumentOutOfRangeException>(() => environment.WithLogAnalyticsLimits(
            new LogAnalyticsLimits { RetentionInDays = retentionInDays, DailyCapInGb = dailyCapInGb }));
    }

    // The publish step wraps what the infrastructure's configuration throws.
    private static string Messages(Exception exception) =>
        exception.InnerException is { } inner ? $"{exception.Message} {Messages(inner)}" : exception.Message;
}
