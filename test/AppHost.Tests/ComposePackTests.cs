using System.Formats.Tar;
using System.IO.Compression;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ComposeNodes;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Aspire.Hosting.Docker.Resources.ServiceNodes.Swarm;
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

    // Each is one that the server refuses, which otherwise shows only once the images are built and sent.
    [Fact]
    public async Task AServiceThatAsksForMoreThanASiteNeedsIsRefusedWithEveryProblemInIt()
    {
        var refusal = await RefusalAsync((builder, _) => builder
            .AddContainer("orders-mail", "mail")
            .WithComposeMemoryLimit(64)
            .PublishAsDockerComposeService((_, service) =>
            {
                service.Privileged = true;
                service.Pid = "host";
                service.Deploy = new Deploy { Replicas = 2 };
                service.Logging = new Logging { Driver = "json-file" };
                service.Volumes.Add(Bind("/etc", readOnly: true));
                service.Volumes.Add(Bind("/srv/orders/../finch/keys", readOnly: true));
                service.Volumes.Add(Bind("/srv/orders/uploads", readOnly: false));
            }));

        Assert.Contains("The service 'orders-mail' sets 'pid', 'privileged', which a site may not.", refusal, StringComparison.Ordinal);
        Assert.Contains("The service 'orders-mail' sets 'replicas' under 'deploy'; expected only 'resources', 'placement'.", refusal, StringComparison.Ordinal);
        Assert.Contains("The service 'orders-mail' logs with 'json-file'; expected 'journald'.", refusal, StringComparison.Ordinal);
        Assert.Contains("The service 'orders-mail' mounts '/etc'; expected", refusal, StringComparison.Ordinal);
        Assert.Contains("The service 'orders-mail' mounts '/srv/orders/../finch/keys'; expected", refusal, StringComparison.Ordinal);
        Assert.Contains("The service 'orders-mail' mounts '/srv/orders/uploads'; expected", refusal, StringComparison.Ordinal);
        Assert.DoesNotContain("'orders-api'", refusal, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFileThatReachesPastTheSiteIsRefusedWithEveryProblemInIt()
    {
        var refusal = await RefusalAsync((_, compose) => compose.ConfigureComposeFile(file =>
        {
            file.Name = "finch";
            file.Secrets["key"] = new Secret { Name = "key", File = "/etc/key" };
            file.Networks["finch_default"] = new Network { Name = "finch_default", External = true };
            file.Volumes["host"] = new Volume { Name = "host", Driver = "local", DriverOpts = { ["device"] = "/" } };
            file.Volumes["remote"] = new Volume { Name = "remote", Driver = "nfs" };
        }));

        Assert.Contains("The file sets 'secrets'; expected only 'name', 'services', 'networks', 'volumes'.", refusal, StringComparison.Ordinal);
        Assert.Contains("The file names its project 'finch'; expected 'orders', or no name.", refusal, StringComparison.Ordinal);
        Assert.Contains("'finch_default' in 'networks' sets 'external', so it is not the site's own.", refusal, StringComparison.Ordinal);
        Assert.Contains("'host' in 'volumes' sets 'driver_opts', so it is not the site's own.", refusal, StringComparison.Ordinal);
        Assert.Contains("'remote' in 'volumes' has the driver 'nfs'; expected 'local', or none.", refusal, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASiteWithTwoServicesOnTheProxysNetworkIsRefused()
    {
        var refusal = await RefusalAsync((builder, _) => builder
            .AddContainer("orders-admin", "admin")
            .WithComposeMemoryLimit(64)
            .PublishAsDockerComposeService((_, service) => service.Networks.Add("caddy_sites")));

        Assert.Contains("The proxy sends visitors to one service on the network 'caddy_sites'; 'orders-api', 'orders-admin' are on it.", refusal, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AServiceThatTheProxyCannotFindIsRefused()
    {
        var refusal = await RefusalAsync((_, compose) => compose.ConfigureComposeFile(file =>
        {
            file.Services[Api].ContainerName = null;
            file.Services[Api].Environment["HTTP_PORTS"] = "8080;8081";
        }));

        Assert.Contains("The proxy cannot find 'orders-api': it needs a container name of lowercase letters, digits, and hyphens that starts with 'orders-', and one port in 'HTTP_PORTS'.", refusal, StringComparison.Ordinal);
    }

    // What a setting holds is known only on the server, which checks it there.
    [Fact]
    public async Task WhatTheServerLetsASiteDoPassesTheCheck() => await CheckAsync(builder =>
    {
        var compose = AddSite(builder).WithJournaldLogging();
        builder.AddContainer("orders-queue", "rabbitmq").WithComposeMemoryLimit(64).WithVolume("orders-queue-data", "/data").PublishAsDockerComposeService((_, service) =>
        {
            service.Volumes.Add(Bind("/srv/orders/certs", readOnly: true));
            service.Volumes.Add(Bind("./certs", readOnly: true));
            service.Volumes.Add(Bind("${ORDERS_CERTIFICATES}", readOnly: true));
        });
        compose.ConfigureComposeFile(file =>
        {
            file.Name = Site;
            file.Services[Api].Environment["HTTP_PORTS"] = "${ORDERS_API_PORT}";
        });
    });

    [Fact]
    public async Task ASiteWithoutAServiceForTheProxyPassesTheCheck() => await CheckAsync(builder =>
    {
        builder.AddDockerComposeEnvironment(Environment).WithDashboard(false).WithPackStep(Site);
        builder.AddContainer("orders-prices", "prices").WithComposeMemoryLimit(64);
    });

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

    private static Volume Bind(string source, bool readOnly) =>
        new() { Name = "bind", Type = "bind", Source = source, Target = $"/mounts/{Path.GetFileName(source)}", ReadOnly = readOnly };

    private static async Task<string> RefusalAsync(Action<IDistributedApplicationBuilder, IResourceBuilder<DockerComposeEnvironmentResource>> change) =>
        (await Assert.ThrowsAnyAsync<Exception>(() => CheckAsync(builder => change(builder, AddSite(builder))))).ToString();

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
