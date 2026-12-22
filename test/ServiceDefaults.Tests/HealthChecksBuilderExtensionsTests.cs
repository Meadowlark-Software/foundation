using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Meadowlark.Foundation.ServiceDefaults.Health;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.ServiceDefaults.Tests;

public sealed class HealthChecksBuilderExtensionsTests
{
    private const string IntegrationCheck = "PostgreSql";
    private const string IntegrationTag = "npgsql";
    private const string MisspelledCheck = "Postgres";

    [Fact]
    public void ExcludingACheckRegisteredLaterAddsTheTagAndKeepsItsOwn()
    {
        var services = new ServiceCollection();
        services.AddHealthChecks().ExcludeFromReadiness(IntegrationCheck);
        services.AddHealthChecks().AddCheck(IntegrationCheck, () => HealthCheckResult.Healthy(), [IntegrationTag]);
        using var provider = services.BuildServiceProvider();

        var check = Assert.Single(provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations);

        Assert.Equal(IntegrationCheck, check.Name);
        Assert.Equal([HealthEndpoints.NotForReadinessTag, IntegrationTag], check.Tags.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ExcludingANameNoCheckHasFailsNamingItAndTheChecksThereAre()
    {
        var services = new ServiceCollection();
        services.AddHealthChecks()
            .AddCheck(IntegrationCheck, () => HealthCheckResult.Healthy())
            .ExcludeFromReadiness(MisspelledCheck);
        using var provider = services.BuildServiceProvider();

        var error = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value);

        Assert.Contains($"'{MisspelledCheck}'", error.Message, StringComparison.Ordinal);
        Assert.Contains($"The registered checks are '{IntegrationCheck}'", error.Message, StringComparison.Ordinal);
    }
}
