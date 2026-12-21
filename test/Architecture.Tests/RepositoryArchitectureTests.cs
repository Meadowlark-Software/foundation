using Meadowlark.Foundation.Architecture.Xunit;
using Meadowlark.Foundation.DataProtection;
using Meadowlark.Foundation.DataProtection.DependencyInjection;
using Meadowlark.Foundation.Jobs.DependencyInjection;
using Meadowlark.Foundation.Jobs;
using Meadowlark.Foundation.Persistence.Postgres;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Platform.DependencyInjection;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class RepositoryArchitectureTests
{
    [Fact]
    public Task ProjectReferencesFollowTheDependencyTable() => ArchitectureAssert.PassesAsync(
        new DependencyTableCheck(FileSystem, RepositoryRoot, "docs/dependencies.md", []), Token);

    [Fact]
    public Task EveryProjectIsInTheSolution() => ArchitectureAssert.PassesAsync(
        new SolutionCheck(FileSystem, RepositoryRoot, SolutionFile, []), Token);

    // The dependency table says these three reference no package.
    [Fact]
    public Task FileFormatsPlatformAndProcessesStandAlone() => ArchitectureAssert.PassesAsync(
        new PackageFreeCheck(FileSystem, RepositoryRoot, ["FileFormats", "Platform", "Processes"]), Token);

    // Each library with a registration method for an interface it declares is checked here, but for two checked beside their
    // own tests: Processes.Windows, which this project cannot reference, and AppHost.Azure, whose method is internal.
    // Platform.Testing, Architecture, Architecture.Xunit and Persistence.Postgres.Testing are used only by tests, which
    // create their types with new.
    [Fact]
    public Task ThePlatformRegistrationMethodRegistersEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(typeof(IFileSystem).Assembly.GetTypes(), services => services.AddPlatformServices(), []), Token);

    [Fact]
    public Task TheJobsRegistrationMethodRegistersEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(typeof(IScheduledJob).Assembly.GetTypes(), services => services.AddJobsServices(), []), Token);

    [Fact]
    public Task TheDataProtectionRegistrationMethodRegistersEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(
            typeof(IDataProtectionKeyStock).Assembly.GetTypes(),
            Registering(builder => builder.AddDataProtectionKeyStock(new SharedDataProtection(), NoStore, importFrom: NoStore)),
            // Made from the store the caller gives.
            ["Meadowlark.Foundation.DataProtection.KeyImport"]),
        Token);

    [Fact]
    public Task TheWebRegistrationMethodsRegisterEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(
            typeof(IPersonSignOuts).Assembly.GetTypes(),
            Registering(builder => builder.AddWebDefaults().AddCookieSignIn()),
            [
                // Told whether it refuses, which depends on the environment.
                "Meadowlark.Foundation.Web.UnlistedProxyGuard",

                // Registered closed, for the roles source AddPersonRoles(caching) is given.
                "Meadowlark.Foundation.Web.Sessions.CachedPersonRoles`1",
            ]),
        Token);

    // ContextMigration<TContext>, DevelopmentSeed<TContext, TData>, ChangeTrackerOutbox<TContext>,
    // ContextStuckOutboxMessages<TContext>, HandlerOutboxRoute<TContext, TEvent> and ContextPersonSessions<TContext> are
    // registered closed, for each context AddPostgresMigration, AddOutbox and AddPostgresSessions are given, each
    // event AddOutboxEvent is given, and each development data AddPostgresDevelopmentData is given.
    [Fact]
    public Task ThePostgresRegistrationMethodsRegisterEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(
            typeof(ISerializableWork).Assembly.GetTypes(),
            Registering(builder =>
            {
                builder.AddPostgresMigrationJob();
                builder.Services.AddPostgresServices();
            }),
            [
                "Meadowlark.Foundation.Persistence.Postgres.Migrations.ContextMigration`1",
                "Meadowlark.Foundation.Persistence.Postgres.Migrations.DevelopmentSeed`2",
                "Meadowlark.Foundation.Persistence.Postgres.Outbox.ChangeTrackerOutbox`1",
                "Meadowlark.Foundation.Persistence.Postgres.Outbox.ContextStuckOutboxMessages`1",
                "Meadowlark.Foundation.Persistence.Postgres.Outbox.HandlerOutboxRoute`2",
                "Meadowlark.Foundation.Persistence.Postgres.Sessions.ContextPersonSessions`1",
            ]),
        Token);

    private static IXmlRepository NoStore(IServiceProvider services) => throw new NotSupportedException("The check resolves nothing.");

    // What a method on a host's builder registers, for a check that gives only the services.
    private static Action<IServiceCollection> Registering(Action<IHostApplicationBuilder> register) => services =>
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        register(builder);
        foreach (var descriptor in builder.Services)
        {
            services.Add(descriptor);
        }
    };
}
