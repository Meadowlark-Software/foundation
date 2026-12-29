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
        new DependencyTableCheck(RepositoryRoot, "docs/dependencies.md"), Token);

    [Fact]
    public Task EveryProjectIsInTheSolution() => ArchitectureAssert.PassesAsync(
        new SolutionCheck(RepositoryRoot, SolutionFile), Token);

    [Fact]
    public Task NoCommittedFileHoldsASecret() => ArchitectureAssert.PassesAsync(
        new CommittedSecretsCheck(RepositoryRoot), Token);

    // The dependency table says these three reference no package.
    [Fact]
    public Task FileFormatsPlatformAndProcessesStandAlone() => ArchitectureAssert.PassesAsync(
        new PackageFreeCheck(RepositoryRoot, ["FileFormats", "Platform", "Processes"]), Token);

    // These tests check each library with a registration method for an interface it declares, except two that their own
    // tests check: Processes.Windows, which this project cannot reference, and AppHost.Azure, whose method is internal.
    // Tests create the types of Platform.Testing, Architecture, and Persistence.Postgres.Testing
    // with new.
    [Fact]
    public Task ThePlatformRegistrationMethodRegistersEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(typeof(IFileSystem).Assembly.GetTypes(), services => services.AddPlatformServices()), Token);

    [Fact]
    public Task TheJobsRegistrationMethodRegistersEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(typeof(IScheduledJob).Assembly.GetTypes(), services => services.AddJobsServices()), Token);

    [Fact]
    public Task TheDataProtectionRegistrationMethodRegistersEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(
            typeof(IDataProtectionKeyStock).Assembly.GetTypes(),
            Registering(builder => builder.AddDataProtectionKeyStock(new SharedDataProtection(), NoStore, importFrom: NoStore)),
            // Created from the store the caller provides.
            ["Meadowlark.Foundation.DataProtection.KeyImport"]),
        Token);

    [Fact]
    public Task TheWebRegistrationMethodsRegisterEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(
            typeof(ISessionSignIn).Assembly.GetTypes(),
            Registering(builder => builder.AddWebDefaults().AddCookieSignIn()),
            [
                // Its constructor takes a flag that depends on the environment.
                "Meadowlark.Foundation.Web.UnlistedProxyGuard",

                // Registered as a closed generic type, for the roles source passed to AddPersonRoles(caching).
                "Meadowlark.Foundation.Web.Sessions.CachedPersonRoles`1",
            ]),
        Token);

    // The exceptions are registered as closed generic types, for each context passed to AddPostgresMigration or
    // AddOutbox, each event passed to AddOutboxEvent, and each development data type passed to
    // AddPostgresDevelopmentData.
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
            ]),
        Token);

    private static IXmlRepository NoStore(IServiceProvider services) => throw new NotSupportedException("The check resolves nothing.");

    // Adapts a method on a host's builder to a check that provides only the services.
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
