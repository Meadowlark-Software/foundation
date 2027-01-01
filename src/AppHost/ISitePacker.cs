using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources;
using Aspire.Hosting.Pipelines;

namespace Meadowlark.Foundation.AppHost;

/// <summary>Defines a method that packs a site's Compose file and images into one file.</summary>
internal interface ISitePacker
{
    /// <summary>Writes the archive to the output folder, once the Compose file is written and the images are built.</summary>
    /// <param name="step">The step that packs.</param>
    /// <param name="compose">The Compose environment the site is published to.</param>
    /// <param name="file">The Compose file as it was written.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task PackAsync(PipelineStepContext step, DockerComposeEnvironmentResource compose, ComposeFile file);
}
