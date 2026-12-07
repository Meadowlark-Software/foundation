using System.Reflection;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using GenericHost = Microsoft.Extensions.Hosting.Host;

namespace Meadowlark.Starling.Architecture.Tests;

public sealed class MigrationJobTests
{
    private const string AssemblyPrefix = "Meadowlark.Starling.";
    private const string HostContext = AssemblyPrefix + "Host.Persistence.HostContext";

    private static readonly PhysicalFileSystem FileSystem = new();

    // A slice's own tests migrate its context themselves, so they pass when the migration host leaves the slice out,
    // and its schema is then never made where the service runs.
    [Fact]
    public void TheMigrationJobMigratesTheContextOfEveryPersistenceProject()
    {
        var builder = MigrationHost();

        var contexts = PersistenceContexts();
        Assert.Contains(HostContext, contexts);
        Assert.Equal(contexts, builder.Services.MigratedContexts().Select(NameOf).Order(StringComparer.Ordinal).ToArray());
    }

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

    // The hosts reference every persistence project, as the dependency table says, so each one's assembly is here.
    private static string[] PersistenceContexts() =>
    [
        .. FileSystem.GetFiles(Path.Combine(RepositoryArchitectureTests.RepositoryRoot(), "src"), "*.Persistence.csproj", recursive: true)
            .Select(path => Assembly.Load(AssemblyPrefix + Path.GetFileNameWithoutExtension(path)))
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsSubclassOf(typeof(DbContext)))
            .Select(NameOf)
            .Order(StringComparer.Ordinal),
    ];

    // A context is a named, non-generic class, so it has a full name.
    private static string NameOf(Type type) => type.FullName!;
}
