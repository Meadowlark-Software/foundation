using Meadowlark.Foundation.Architecture.Xunit;
using Meadowlark.Foundation.Hosting.DependencyInjection;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Persistence.Postgres;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Platform.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Architecture.Tests;

/// <summary>Holds this repository to the rules its own checks enforce.</summary>
public sealed class RepositoryArchitectureTests
{
    private const string SolutionFile = "Foundation.slnx";

    private static readonly PhysicalFileSystem FileSystem = new();

    private static readonly Lazy<string> RepositoryRoot = new(FindRepositoryRoot);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public Task ProjectReferencesFollowTheDependencyTable() => ArchitectureAssert.PassesAsync(
        new DependencyTableCheck(FileSystem, RepositoryRoot.Value, "AGENTS.md", []), Token);

    [Fact]
    public Task EveryProjectIsInTheSolution() => ArchitectureAssert.PassesAsync(
        new SolutionCheck(FileSystem, RepositoryRoot.Value, SolutionFile, []), Token);

    // The dependency table says these reference no package.
    [Fact]
    public Task HostingAndPlatformStandAlone() => ArchitectureAssert.PassesAsync(
        new PackageFreeCheck(FileSystem, RepositoryRoot.Value, ["Hosting", "Platform"]), Token);

    // Only Platform, Hosting and Persistence.Postgres are checked: Platform.Testing, Architecture, Architecture.Xunit and
    // Persistence.Postgres.Testing are used only by tests, which create their types with new, and ServiceDefaults and Web
    // declare no interface of their own.
    [Fact]
    public Task ThePlatformRegistrationMethodRegistersEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(typeof(IFileSystem).Assembly.GetTypes(), services => services.AddPlatformServices(), []), Token);

    [Fact]
    public Task TheHostingRegistrationMethodRegistersEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(typeof(IScheduledJob).Assembly.GetTypes(), services => services.AddHostingServices(), []), Token);

    // ContextMigration<TContext>, ChangeTrackerOutbox<TContext>, HandlerOutboxRoute<TContext, TEvent> and
    // ContextPersonSessions<TContext> are registered closed, for each context AddPostgresMigration, AddOutbox and
    // AddPostgresSessions are given, and each event AddOutboxEvent is given.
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
                "Meadowlark.Foundation.Persistence.Postgres.Outbox.ChangeTrackerOutbox`1",
                "Meadowlark.Foundation.Persistence.Postgres.Outbox.HandlerOutboxRoute`2",
                "Meadowlark.Foundation.Persistence.Postgres.Sessions.ContextPersonSessions`1",
            ]),
        Token);

    private static string FindRepositoryRoot() =>
        FileSystem.FindAncestorContaining(AppContext.BaseDirectory, SolutionFile)
        ?? throw new InvalidOperationException($"No directory above '{AppContext.BaseDirectory}' contains {SolutionFile}.");
}
