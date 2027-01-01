using System.Formats.Tar;
using System.IO.Compression;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Publishing;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

// Aspire may still change its container runtime, which the tests stand in for so that they build no image.
#pragma warning disable ASPIRECONTAINERRUNTIME001, ASPIREPIPELINES003

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ComposePackTests
{
    private const string Site = "orders";
    private const string Api = "orders-api";
    private const string Migrations = "orders-migrations";
    private const string Environment = "orders-env";
    private const string SavedImages = "the images";

    [Fact]
    public async Task AVersionHoldsTheComposeFileTheImagesAndTheirSettings()
    {
        var packed = await PackAsync(builder => AddSite(builder), Runtime(), new FakeImageSaver());

        Assert.Equal(["docker-compose.yaml", "images.env", "images.tar"], packed.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("AllowedHosts: \"${SITE_HOST}\"", packed["docker-compose.yaml"], StringComparison.Ordinal);
        Assert.Equal(SavedImages, packed["images.tar"]);
    }

    // Aspire otherwise reads every parameter before it builds, waits for the missing ones, and keeps the values on the
    // computer for the next deploy. Here it can ask no one, so it would go on without them, and only the reading shows.
    [Fact]
    public async Task NoParameterIsReadToPackAVersion()
    {
        var read = false;

        await PackAsync(
            builder =>
            {
                AddSite(builder);
                builder.AddParameter("watched", () =>
                {
                    read = true;
                    return "a value";
                });
            },
            Runtime(),
            new FakeImageSaver());

        Assert.False(read);
    }

    // Aspire leaves an image under the tag "latest", and under localhost/ in Podman, and the server finds it by neither.
    [Fact]
    public async Task EachImageTheAppHostBuildsIsSavedUnderTheNameThatItsSettingGives()
    {
        var runtime = Runtime();
        var saver = new FakeImageSaver();

        var packed = await PackAsync(builder => AddSite(builder), runtime, saver);

        var settings = packed["images.env"].Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split('=')).ToDictionary(line => line[0], line => line[1]);
        Assert.Equal(["ORDERS_API_IMAGE", "ORDERS_MIGRATIONS_IMAGE"], settings.Keys.Order(StringComparer.Ordinal));
        Assert.Matches("^orders-api:aspire-deploy-[0-9]+$", settings["ORDERS_API_IMAGE"]);
        Assert.Equal(settings.Values.Select(image => $"docker.io/library/{image}").Order(StringComparer.Ordinal), saver.Images.Order(StringComparer.Ordinal));
        foreach (var (local, version) in new[] { (Api, settings["ORDERS_API_IMAGE"]), (Migrations, settings["ORDERS_MIGRATIONS_IMAGE"]) })
        {
            await runtime.Received().TagImageAsync($"{local}:latest", $"docker.io/library/{version}", Arg.Any<CancellationToken>());
            await runtime.Received().RemoveImageAsync($"docker.io/library/{version}", Arg.Any<CancellationToken>());
        }
    }

    [Fact]
    public async Task AFileThatTheServerWouldRefuseIsRefusedWithEveryProblemInIt()
    {
        var refusal = await Assert.ThrowsAnyAsync<Exception>(() => CheckAsync(builder =>
        {
            var compose = AddSite(builder);
            builder.AddContainer("cache", "redis").WithComposeMemoryLimit(64);
            builder.AddContainer("orders-queue", "rabbitmq");
            builder.AddContainer("orders-site", "caddy").WithComposeMemoryLimit(64).WithVolume("caddy_sites", "/sites");
            builder.AddContainer("orders-mail", "mail").WithComposeMemoryLimit(64).PublishAsDockerComposeService((_, service) =>
            {
                service.ContainerName = "mail";
                service.Ports.Add("25:25");
            });
        }));

        var message = refusal.ToString();
        Assert.Contains("The service 'cache' has a name that does not start with 'orders-'.", message, StringComparison.Ordinal);
        Assert.Contains("The service 'orders-queue' has no memory limit.", message, StringComparison.Ordinal);
        Assert.Contains("The container of 'orders-mail' has the name 'mail'", message, StringComparison.Ordinal);
        Assert.Contains("The service 'orders-mail' takes the host's port '25:25'", message, StringComparison.Ordinal);
        Assert.DoesNotContain("'orders-api'", message, StringComparison.Ordinal);
        Assert.Contains("The service 'orders-site' mounts the shared proxy's volume", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoImageIsBuiltForAFileThatIsRefused()
    {
        var images = Substitute.For<IResourceContainerImageManager>();

        await Assert.ThrowsAnyAsync<Exception>(() => PackAsync(
            builder =>
            {
                AddSite(builder);
                builder.AddContainer("cache", "redis");
            },
            Runtime(),
            new FakeImageSaver(),
            images));

        Assert.Empty(images.ReceivedCalls());
    }

    [Fact]
    public async Task AFileThatTheServerTakesPassesTheCheck() => await CheckAsync(builder => AddSite(builder));

    [Theory]
    [InlineData("")]
    [InlineData("Orders")]
    [InlineData("1orders")]
    [InlineData("orders_api")]
    public void ANameThatIsNotASitesIsRefusedWhenTheAppHostRunsToo(string site)
    {
        var compose = Model.CreateBuilder().AddDockerComposeEnvironment(Environment);

        Assert.Throws<ArgumentException>(() => compose.WithPackStep(site));
    }

    [Theory]
    [InlineData("Docker", "docker", "save --output images.tar a b")]
    [InlineData("Podman", "podman", "save --multi-image-archive --output images.tar a b")]
    public void EachRuntimeSavesEveryImageToOneFile(string runtime, string program, string arguments)
    {
        var command = CommandLineImageSaver.CommandFor(runtime, ["a", "b"], "images.tar");

        Assert.Equal(program, command.FileName);
        Assert.Equal(arguments, string.Join(' ', command.ArgumentList));
    }

    [Fact]
    public void ARuntimeThatCannotSaveImagesIsNamed()
    {
        var refusal = Assert.Throws<InvalidOperationException>(() => CommandLineImageSaver.CommandFor("WSLC", ["a"], "images.tar"));

        Assert.Contains("'WSLC'; expected Docker or Podman", refusal.Message, StringComparison.Ordinal);
    }

    private static IResourceBuilder<DockerComposeEnvironmentResource> AddSite(IDistributedApplicationBuilder builder)
    {
        var compose = builder.AddDockerComposeEnvironment(Environment).WithDashboard(false).WithPackStep(Site);
        var database = builder.AddServiceDatabase(Site, Model.MigrationsProject);
        database.Server.WithComposeMemoryLimit(1024);
        database.Migrations.WithComposeMemoryLimit(512);
        var api = builder
            .AddDotnetProject(Api, Model.ApiProject)
            .WithServiceDatabase(database)
            .WithEnvironment("Mail__Key", builder.AddParameter("mail-key", secret: true))
            .WithComposeMemoryLimit(512);
        compose.AddCaddySite(builder.AddParameter("site-host"), api);
        return compose;
    }

    private static Task<bool> CheckAsync(Action<IDistributedApplicationBuilder> model) => Model.RunStepAsync($"check-{Site}", model, _ => Task.FromResult(true));

    private static Task<Dictionary<string, string>> PackAsync(
        Action<IDistributedApplicationBuilder> model, IContainerRuntime runtime, IImageSaver saver, IResourceContainerImageManager? images = null) =>
        Model.RunStepAsync(
            $"pack-{Site}",
            builder =>
            {
                model(builder);
                var runtimes = Substitute.For<IContainerRuntimeResolver>();
                runtimes.ResolveAsync(Arg.Any<CancellationToken>()).Returns(runtime);
                builder.Services.AddSingleton(runtimes);
                builder.Services.AddSingleton(saver);
                builder.Services.AddSingleton(images ?? Substitute.For<IResourceContainerImageManager>());
            },
            ReadArchiveAsync).WaitAsync(TimeSpan.FromMinutes(1), Token);

    private static async Task<Dictionary<string, string>> ReadArchiveAsync(string output)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        await using var archive = new FileStream(Path.Combine(output, ComposePackBuilderExtensions.ArchiveName), FileMode.Open);
        await using var compressed = new GZipStream(archive, CompressionMode.Decompress);
        await using var tar = new TarReader(compressed);
        while (await tar.GetNextEntryAsync(copyData: true, Token) is { } entry)
        {
            using var reader = new StreamReader(entry.DataStream ?? Stream.Null);
            files[entry.Name] = await reader.ReadToEndAsync(Token);
        }

        return files;
    }

    private static IContainerRuntime Runtime()
    {
        var runtime = Substitute.For<IContainerRuntime>();
        runtime.Name.Returns("Docker");
        runtime.CheckIfRunningAsync(Arg.Any<CancellationToken>()).Returns(true);
        return runtime;
    }

    private sealed class FakeImageSaver : IImageSaver
    {
        public IReadOnlyList<string> Images { get; private set; } = [];

        public Task SaveAsync(string runtime, IReadOnlyList<string> images, string path, CancellationToken cancellationToken)
        {
            Images = images;
            return FileSystem.Files.WriteTextAsync(path, SavedImages, cancellationToken);
        }
    }
}
