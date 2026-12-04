using Meadowlark.Foundation.Architecture.Xunit;
using Meadowlark.Foundation.Hosting.DependencyInjection;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Persistence.Postgres;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Platform.DependencyInjection;
using Meadowlark.Foundation.Platform.Testing;
using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Architecture.Tests;

/// <summary>Holds this repository to the rules its own checks enforce.</summary>
public sealed class RepositoryArchitectureTests
{
    private const string SolutionFile = "Foundation.slnx";

    private static readonly string[] CodeDirectories = ["src", "test"];

    private static readonly PhysicalFileSystem FileSystem = new();

    private static readonly Lazy<string> RepositoryRoot = new(FindRepositoryRoot);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static SourceSet Sources => new()
    {
        FileSystem = FileSystem,
        RepositoryRoot = RepositoryRoot.Value,
        Directories = CodeDirectories,
    };

    [Fact]
    public Task ProjectReferencesFollowTheDependencyTable() => ArchitectureAssert.PassesAsync(
        new DependencyTableCheck(FileSystem, RepositoryRoot.Value, "AGENTS.md", []), Token);

    // Only Platform, Hosting and Persistence.Postgres are checked: Platform.Testing, Architecture and Architecture.Xunit are used only by
    // tests, which create their types with new, and ServiceDefaults declares no interface of its own.
    [Fact]
    public Task ThePlatformRegistrationMethodRegistersEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(typeof(IFileSystem).Assembly.GetTypes(), services => services.AddPlatformServices(), []), Token);

    [Fact]
    public Task TheHostingRegistrationMethodRegistersEachBehaviorType() => ArchitectureAssert.PassesAsync(
        new RegistrationCheck(typeof(IScheduledJob).Assembly.GetTypes(), services => services.AddHostingServices(), []), Token);

    // ContextMigration<TContext> is registered closed, for each context AddPostgresMigration is given.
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
            ["Meadowlark.Foundation.Persistence.Postgres.Migrations.ContextMigration`1"]),
        Token);

    [Fact]
    public Task ClassesAreSealed() => ArchitectureAssert.PassesAsync(
        new SealedCheck(
            [
                .. typeof(IFileSystem).Assembly.GetTypes(),
                .. typeof(IScheduledJob).Assembly.GetTypes(),
                .. typeof(ISerializableWork).Assembly.GetTypes(),
                .. typeof(InMemoryFileSystem).Assembly.GetTypes(),
                .. typeof(ServiceDefaultsHostApplicationBuilderExtensions).Assembly.GetTypes(),
                .. typeof(IArchitectureCheck).Assembly.GetTypes(),
                .. typeof(ArchitectureAssert).Assembly.GetTypes(),
                .. typeof(RepositoryArchitectureTests).Assembly.GetTypes(),
            ],
            [typeof(Samples.Unsealed).FullName!]), // A nested class has a full name.
        Token);

    [Fact]
    public Task TypesAndMethodsStayWithinSizeLimits() => ArchitectureAssert.PassesAsync(
        new TypeShapeCheck(Sources, new TypeShapeLimits(), []), Token);

    [Fact]
    public Task NullIsLeftToTheCompiler() => ArchitectureAssert.PassesAsync(new NullGuardCheck(Sources, []), Token);

    [Fact]
    public Task CodeCitesNoRule() => ArchitectureAssert.PassesAsync(
        new CitationCheck(Sources, [CitationCheck.RuleId], ["test/Architecture.Tests/CitationCheckTests.cs"]), Token);

    private static string FindRepositoryRoot()
    {
        for (var directory = AppContext.BaseDirectory; directory is not null; directory = Path.GetDirectoryName(directory))
        {
            if (FileSystem.FileExists(Path.Combine(directory, SolutionFile)))
            {
                return directory;
            }
        }

        throw new InvalidOperationException($"No directory above '{AppContext.BaseDirectory}' contains {SolutionFile}.");
    }
}
