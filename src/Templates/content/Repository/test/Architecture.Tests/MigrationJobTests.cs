using Meadowlark.Foundation.Architecture;
using Meadowlark.Foundation.Architecture.Xunit;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Platform.Testing;
using Microsoft.Extensions.Hosting;
using GenericHost = Microsoft.Extensions.Hosting.Host;

namespace Meadowlark.Starling.Architecture.Tests;

public sealed class MigrationJobTests
{
    private const string AssemblyPrefix = "Meadowlark.Starling.";

    private static readonly PhysicalFileSystem FileSystem = new();

    // A slice's own tests migrate its context themselves, so they pass even when the migration host leaves the slice out
    // and its schema is never created where the service runs.
    [Fact]
    public Task TheMigrationJobMigratesTheContextOfEveryPersistenceProject() => ArchitectureAssert.PassesAsync(
        new MigrationCheck(FileSystem, RepositoryRoot.Path, AssemblyPrefix, MigrationHost().Services.MigratedContexts()),
        TestContext.Current.CancellationToken);

    // The job refuses to migrate a context whose model differs from its migrations, such as after a Foundation default
    // changes. The next migration would then include that difference, such as renamed tables.
    [Fact]
    public void EveryContextTheJobMigratesMatchesItsMigrations()
    {
        using var host = MigrationHost().Build();

        Assert.Empty(host.Services.ContextsWithPendingModelChanges());
    }

    private static HostApplicationBuilder MigrationHost()
    {
        // In development, the job stores its keys unencrypted, so it needs no encryption settings.
        var builder = GenericHost.CreateEmptyApplicationBuilder(
            new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        // Registering a context needs a connection string; nothing here connects to it.
        builder.Configuration[$"ConnectionStrings:{Program.Database}"] = "Host=localhost";
        Program.AddMigrations(builder);
        return builder;
    }
}
