using Meadowlark.Foundation.Architecture.Xunit;
using Meadowlark.Foundation.Hosting.DependencyInjection;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Persistence.Postgres;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Platform.DependencyInjection;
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

    // The dependency table says Platform and Processes reference no package. Hosting references only
    // Microsoft.Extensions.Configuration.Binder, for AddSettings.
    [Fact]
    public Task PlatformAndProcessesStandAlone() => ArchitectureAssert.PassesAsync(
        new PackageFreeCheck(FileSystem, RepositoryRoot, ["Platform", "Processes"]), Token);

    // Only Platform, Hosting and Persistence.Postgres are checked here. Processes.Windows.Tests checks Processes.Windows,
    // which this project cannot reference. Platform.Testing, Architecture, Architecture.Xunit and Persistence.Postgres.Testing
    // are used only by tests, which create their types with new, and the rest have no registration method of their own for an
    // interface they declare.
    [Fact]
    public Task ThePlatformRegistrationMethodRegistersEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(
            typeof(IFileSystem).Assembly.GetTypes(),
            services => services.AddPlatformServices(),
            // A value each kind of file describes itself with; it has no services.
            ["Meadowlark.Foundation.Platform.Configuration.ConfigFormat`2"]), Token);

    [Fact]
    public Task TheHostingRegistrationMethodRegistersEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(typeof(IScheduledJob).Assembly.GetTypes(), services => services.AddHostingServices(), []), Token);

    // ContextMigration<TContext>, DevelopmentSeed<TContext, TData>, ChangeTrackerOutbox<TContext>,
    // ContextStuckOutboxMessages<TContext>, HandlerOutboxRoute<TContext, TEvent> and ContextPersonSessions<TContext> are
    // registered closed, for each context AddPostgresMigration, AddOutbox and AddPostgresSessions are given, each
    // event AddOutboxEvent is given, and each development data AddPostgresDevelopmentData is given.
    [Fact]
    public Task ThePostgresRegistrationMethodsRegisterEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(
            typeof(ISerializableWork).Assembly.GetTypes(),
            services =>
            {
                var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
                builder.AddPostgresMigrationJob();
                builder.Services.AddPostgresServices();
                foreach (var descriptor in builder.Services)
                {
                    services.Add(descriptor);
                }
            },
            [
                "Meadowlark.Foundation.Persistence.Postgres.Migrations.ContextMigration`1",
                "Meadowlark.Foundation.Persistence.Postgres.Migrations.DevelopmentSeed`2",
                "Meadowlark.Foundation.Persistence.Postgres.Outbox.ChangeTrackerOutbox`1",
                "Meadowlark.Foundation.Persistence.Postgres.Outbox.ContextStuckOutboxMessages`1",
                "Meadowlark.Foundation.Persistence.Postgres.Outbox.HandlerOutboxRoute`2",
                "Meadowlark.Foundation.Persistence.Postgres.Sessions.ContextPersonSessions`1",
            ]),
        Token);
}
