using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.AppHost.Tests.Shared;

// Built in the repository template's app host directory, so the projects it adds are the template's own.
// Static because it holds only pure helpers.
public static class Model
{
    public const string MigrationsProject = "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj";
    public const string ApiProject = "../Web.Api.Host/Web.Api.Host.csproj";

    public static IDistributedApplicationBuilder CreateBuilder() => CreateBuilder([]);

    // Uses the arguments with which `aspire publish` starts an app host, and with which a service's test builds its
    // model.
    public static IDistributedApplicationBuilder CreatePublishBuilder() => CreateBuilder(["--operation", "publish"]);

    // The publishers read the model only as the app starts, so running the publish step is the only way to see what
    // they write.
    public static Task<IReadOnlyDictionary<string, string>> PublishAsync(Action<IDistributedApplicationBuilder> model) =>
        RunStepAsync("publish", model, async output =>
        {
            var files = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var file in FileSystem.Directories.EnumerateFilesRecursively(output, "*"))
            {
                files[Path.GetRelativePath(output, file).Replace('\\', '/')] = await FileSystem.Files.ReadTextAsync(file, Token);
            }

            return (IReadOnlyDictionary<string, string>)files;
        });

    // Runs one step and those it depends on, as `aspire do` does, and reads the output folder before it is deleted.
    public static async Task<T> RunStepAsync<T>(string step, Action<IDistributedApplicationBuilder> model, Func<string, Task<T>> read)
    {
        var parent = Path.Combine(Path.GetTempPath(), $"apphost-publish-{Guid.NewGuid():N}");
        FileSystem.Directories.Create(parent);
        // Left for the publishers to create, as `aspire publish` does.
        var output = Path.Combine(parent, "output");
        try
        {
            var builder = CreateBuilder(["--operation", "publish", "--step", step, "--output-path", output]);
            model(builder);
            using (var app = builder.Build())
            {
                await app.RunAsync(Token);
            }

            return await read(output);
        }
        finally
        {
            FileSystem.Directories.Delete(parent, recursive: true);
        }
    }

    // Raises the event that Aspire raises when the app starts, before the orchestrator or any publisher reads the
    // model. When run, Aspire's own handlers need the orchestrator's paths but start nothing, so the paths do not have
    // to exist.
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

    // Reads each value as the expression a deployment resolves, so nothing has to be started or allocated.
    public static async Task<IReadOnlyDictionary<string, string>> EnvironmentAsync(IResource resource)
    {
        var configuration = await ExecutionConfigurationBuilder.Create(resource)
            .WithEnvironmentVariablesConfig()
            .BuildAsync(new DistributedApplicationExecutionContext(DistributedApplicationOperation.Publish), NullLogger.Instance, Token);
        Assert.Null(configuration.Exception);
        return configuration.EnvironmentVariables.ToDictionary(variable => variable.Key, variable => variable.Value, StringComparer.Ordinal);
    }

    // Aspire makes every .NET project wait for the build of the projects, an internal resource that the tests ignore.
    public static IReadOnlyList<WaitAnnotation> Waits(IResource resource) =>
        [.. resource.Annotations.OfType<WaitAnnotation>().Where(wait => wait.Resource.GetType().Name != "DotnetProjectBuildResource")];
}
