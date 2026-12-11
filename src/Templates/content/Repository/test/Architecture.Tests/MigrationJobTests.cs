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

    // A slice's own tests migrate its context themselves, so they pass when the migration host leaves the slice out,
    // and its schema is then never made where the service runs.
    [Fact]
    public Task TheMigrationJobMigratesTheContextOfEveryPersistenceProject() => ArchitectureAssert.PassesAsync(
        new MigrationCheck(FileSystem, RepositoryRoot.Path, AssemblyPrefix, MigrationHost().Services.MigratedContexts()),
        TestContext.Current.CancellationToken);

    // A context the job builds differently from how its migrations were made, such as after a Foundation default
    // changes, would have its next migration rename its tables, and the job refuses to migrate it until then.
    [Fact]
    public void EveryContextTheJobMigratesMatchesItsMigrations()
    {
        using var host = MigrationHost().Build();

        Assert.Empty(host.Services.ContextsWithPendingModelChanges());
    }

    private static HostApplicationBuilder MigrationHost()
    {
        // In development, as the job then stores its keys unencrypted and needs no settings for how to encrypt them.
        var builder = GenericHost.CreateEmptyApplicationBuilder(
            new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        // Registering a context needs a connection string; nothing here connects to it.
        builder.Configuration[$"ConnectionStrings:{Program.Database}"] = "Host=localhost";
        Program.AddMigrations(builder);
        return builder;
    }
}
