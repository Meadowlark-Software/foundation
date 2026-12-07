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
        // In development, as the job then stores its keys unencrypted and needs no settings for how to encrypt them.
        var builder = GenericHost.CreateEmptyApplicationBuilder(
            new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        // Registering a context needs a connection string; no container is built, so nothing connects to it.
        builder.Configuration[$"ConnectionStrings:{Program.Database}"] = "Host=localhost";

        Program.AddMigrations(builder);

        var contexts = PersistenceContexts();
        Assert.Contains(HostContext, contexts);
        Assert.Equal(contexts, builder.Services.MigratedContexts().Select(NameOf).Order(StringComparer.Ordinal).ToArray());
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
