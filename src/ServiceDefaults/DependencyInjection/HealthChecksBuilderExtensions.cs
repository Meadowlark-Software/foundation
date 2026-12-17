using Meadowlark.Foundation.ServiceDefaults.Health;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Meadowlark.Foundation.ServiceDefaults.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that choose which health checks the readiness probe runs.</summary>
public static class HealthChecksBuilderExtensions
{
    /// <summary>Excludes the named health checks from <see cref="HealthEndpoints.ReadyPath"/>, whichever package registered them.</summary>
    /// <param name="checks">The health checks builder.</param>
    /// <param name="names">
    /// The names of the checks to exclude, such as <c>PostgreSql</c> from Aspire.Npgsql, or
    /// <c>PostgreSql_&lt;name&gt;</c> for a keyed data source.
    /// </param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// A name matches no registered check. The process then fails to start, and the message lists the registered checks.
    /// </exception>
    /// <remarks>
    /// The checks are tagged with <see cref="HealthEndpoints.NotForReadinessTag"/> after every registration has run, so the
    /// order of calls does not matter. An unmatched name fails so that a check renamed by an upgrade does not return to
    /// readiness unnoticed.
    /// </remarks>
    public static IHealthChecksBuilder ExcludeFromReadiness(this IHealthChecksBuilder checks, params string[] names)
    {
        checks.Services.PostConfigure<HealthCheckServiceOptions>(options =>
        {
            foreach (var name in names)
            {
                var registration = options.Registrations.FirstOrDefault(check => string.Equals(check.Name, name, StringComparison.Ordinal))
                    ?? throw new InvalidOperationException(
                        $"ExcludeFromReadiness names the health check '{name}', but no check has that name; the checks are {string.Join(", ", options.Registrations.Select(check => $"'{check.Name}'"))}.");
                registration.Tags.Add(HealthEndpoints.NotForReadinessTag);
            }
        });
        return checks;
    }
}
