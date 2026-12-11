using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.AppHost.Tests.Shared;

/// <summary>
/// An app host's model, built without running it, in the repository template's app host directory, so the projects it
/// adds are the template's own; and what its resources would be given when published.
/// </summary>
/// <remarks>Static because it holds only pure helpers.</remarks>
public static class Model
{
    public const string MigrationsProject = "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj";
    public const string ApiProject = "../Web.Api.Host/Web.Api.Host.csproj";

    public static IDistributedApplicationBuilder CreateBuilder() => CreateBuilder([]);

    // As `aspire publish` starts an app host, and as a service's test builds its app host's model to read what a deployment gives.
    public static IDistributedApplicationBuilder CreatePublishBuilder() => CreateBuilder(["--operation", "publish"]);

    // Runs Aspire's publish step, as `aspire publish` does, and gives each file it writes by its name in the output
    // directory; the publishers read the model only as the app starts, so this is the only way to see what they write.
    public static async Task<IReadOnlyDictionary<string, string>> PublishAsync(Action<IDistributedApplicationBuilder> model)
    {
        var output = Path.Combine(Path.GetTempPath(), $"apphost-publish-{Guid.NewGuid():N}");
        FileSystem.CreateDirectory(output);
        try
        {
            var builder = CreateBuilder(["--operation", "publish", "--step", "publish", "--output-path", output]);
            model(builder);
            using (var app = builder.Build())
            {
                await app.RunAsync(Token);
            }

            var files = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var file in FileSystem.GetFiles(output, "*", recursive: true))
            {
                files[Path.GetRelativePath(output, file).Replace('\\', '/')] = await FileSystem.ReadAllTextAsync(file, Token);
            }

            return files;
        }
        finally
        {
            FileSystem.DeleteDirectory(output, recursive: true);
        }
    }

    // Raises the event the app raises as it starts, run or published, before the orchestrator or any publisher reads the
    // model. Run, starting itself would need Aspire's orchestrator, whose paths
    // Aspire's own handlers of the event ask for though they start nothing, so they are given ones that are not there.
    public static async Task StartingAsync(IDistributedApplicationBuilder builder)
    {
        if (!builder.ExecutionContext.IsPublishMode)
        {
            builder.Configuration["DcpPublisher:CliPath"] = Path.Combine(Path.GetTempPath(), "no-dcp");
            builder.Configuration["DcpPublisher:DashboardPath"] = Path.Combine(Path.GetTempPath(), "no-dashboard");
        }

        using var app = builder.Build();
        var model = app.Services.GetRequiredService<DistributedApplicationModel>();
        await builder.Eventing.PublishAsync(new BeforeStartEvent(app.Services, model), Token);
    }

    private static IDistributedApplicationBuilder CreateBuilder(string[] args) =>
        DistributedApplication.CreateBuilder(new DistributedApplicationOptions
        {
            Args = args,
            DisableDashboard = true,
            ProjectDirectory = Path.Combine(RepositoryRoot, "src", "Templates", "content", "Repository", "src", "AppHost"),
        });

    // Publishing writes each value as the expression a deployment resolves, so nothing has to be started or allocated.
    public static async Task<IReadOnlyDictionary<string, string>> EnvironmentAsync(IResource resource)
    {
        var configuration = await ExecutionConfigurationBuilder.Create(resource)
            .WithEnvironmentVariablesConfig()
            .BuildAsync(new DistributedApplicationExecutionContext(DistributedApplicationOperation.Publish), NullLogger.Instance, Token);
        Assert.Null(configuration.Exception);
        return configuration.EnvironmentVariables.ToDictionary(variable => variable.Key, variable => variable.Value, StringComparer.Ordinal);
    }

    // Aspire makes every .NET project wait for the build of the projects, an internal resource that is not ours to check.
    public static IReadOnlyList<WaitAnnotation> Waits(IResource resource) =>
        [.. resource.Annotations.OfType<WaitAnnotation>().Where(wait => wait.Resource.GetType().Name != "DotnetProjectBuildResource")];
}
