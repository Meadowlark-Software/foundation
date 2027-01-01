using System.Diagnostics.CodeAnalysis;
using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources;
using Aspire.Hosting.Pipelines;
using Aspire.Hosting.Publishing;
using Microsoft.Extensions.Logging;

// Aspire may still change its container runtime. Only it says whether Docker or Podman built the images.
#pragma warning disable ASPIRECONTAINERRUNTIME001

namespace Meadowlark.Foundation.AppHost;

/// <summary>Packs a site into a compressed tar file.</summary>
[SuppressMessage("ApiDesign", "RS0030:Do not use banned APIs", Justification = "No project that this package may reference has a seam over files, so ISitePacker is that seam.")]
internal sealed class TarGzSitePacker : ISitePacker
{
    private const string ComposeName = "docker-compose.yaml";

    // Podman otherwise names its images localhost/…, which the server would not find. Docker leaves this prefix off again.
    private const string Registry = "docker.io/library/";

    private readonly IContainerRuntimeResolver _runtimes;
    private readonly IImageSaver _images;
    private readonly IPipelineOutputService _output;

    public TarGzSitePacker(IContainerRuntimeResolver runtimes, IImageSaver images, IPipelineOutputService output)
    {
        _runtimes = runtimes;
        _images = images;
        _output = output;
    }

    public async Task PackAsync(PipelineStepContext step, DockerComposeEnvironmentResource compose, ComposeFile file)
    {
        var token = step.CancellationToken;
        var built = await BuiltImagesAsync(step, file);
        var runtime = await _runtimes.ResolveAsync(token);

        // Where Aspire's publisher writes the Compose file.
        var folder = step.Model.Resources.OfType<IComputeEnvironmentResource>().Count() > 1
            ? _output.GetOutputDirectory(compose)
            : _output.GetOutputDirectory();
        var images = Path.Combine(folder, "images.tar");
        foreach (var image in built)
        {
            await runtime.TagImageAsync(image.Local, Registry + image.Version, token);
        }

        try
        {
            await _images.SaveAsync(runtime.Name, [.. built.Select(image => Registry + image.Version)], images, token);
            await WriteAsync(folder, images, built, token);
        }
        finally
        {
            File.Delete(images);

            // Otherwise every version packed on this computer keeps its images there. The tag that Aspire gave stays.
            foreach (var image in built)
            {
                await runtime.RemoveImageAsync(Registry + image.Version, CancellationToken.None);
            }
        }

        step.Logger.LogInformation("Packed {Count} images into {Archive}.", built.Count, Path.Combine(folder, ComposePackBuilderExtensions.ArchiveName));
    }

    private static async Task<IReadOnlyList<BuiltImage>> BuiltImagesAsync(PipelineStepContext step, ComposeFile file)
    {
        var built = new List<BuiltImage>();
        foreach (var resource in step.Model.Resources.Where(resource => resource.RequiresImageBuild()))
        {
            // A client has no service of its own: its files are in another image.
            if (!file.Services.TryGetValue(resource.Name.ToLowerInvariant(), out var service) || service.Image is not ['$', '{', .. var setting, '}'])
            {
                continue;
            }

            IValueProvider version = new ContainerImageReference(resource);
            built.Add(new BuiltImage
            {
                Setting = setting,
                Local = $"{resource.Name.ToLowerInvariant()}:latest",
                Version = await version.GetValueAsync(step.CancellationToken)
                    ?? throw new InvalidOperationException($"The image of '{resource.Name}' has no name; expected one such as '{resource.Name}:1'."),
            });
        }

        return built.Count > 0
            ? built
            : throw new InvalidOperationException("The Compose file has no service whose image the app host builds; expected at least one to pack.");
    }

    private static async Task WriteAsync(string folder, string images, IReadOnlyList<BuiltImage> built, CancellationToken cancellationToken)
    {
        var settings = string.Concat(built.Select(image => $"{image.Setting}={image.Version}\n"));
        await using var archive = File.Create(Path.Combine(folder, ComposePackBuilderExtensions.ArchiveName));
        await using var compressed = new GZipStream(archive, CompressionLevel.Fastest);
        await using var tar = new TarWriter(compressed, TarEntryFormat.Pax);
        await tar.WriteEntryAsync(Path.Combine(folder, ComposeName), ComposeName, cancellationToken);
        await tar.WriteEntryAsync(
            new PaxTarEntry(TarEntryType.RegularFile, "images.env") { DataStream = new MemoryStream(Encoding.UTF8.GetBytes(settings)) }, cancellationToken);
        await tar.WriteEntryAsync(images, "images.tar", cancellationToken);
    }

    /// <summary>Represents an image that the app host built.</summary>
    private sealed record BuiltImage
    {
        /// <summary>Gets the setting that names the image in the Compose file, such as <c>ORDERS_API_IMAGE</c>.</summary>
        public required string Setting { get; init; }

        /// <summary>Gets the name that the image was built with, such as <c>orders-api:latest</c>.</summary>
        public required string Local { get; init; }

        /// <summary>Gets the name that is this version's alone, such as <c>orders-api:aspire-deploy-20261231120000</c>.</summary>
        public required string Version { get; init; }
    }
}
