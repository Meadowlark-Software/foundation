using System.Text.RegularExpressions;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources;
using Aspire.Hosting.Pipelines;
using Meadowlark.Foundation.AppHost.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>
/// Provides an extension method that packs a version of a site into one file, to send to a server that runs it with Docker
/// Compose.
/// </summary>
public static partial class ComposePackBuilderExtensions
{
    /// <summary>The name of the file that the pack step writes to the output folder.</summary>
    public const string ArchiveName = "version.tar.gz";

    /// <summary>
    /// Adds the step <c>pack-&lt;site&gt;</c>, which builds the site's images and packs them with its Compose file into
    /// <see cref="ArchiveName"/>. When the app host runs, does nothing.
    /// </summary>
    /// <param name="compose">The Compose environment the site is published to.</param>
    /// <param name="site">
    /// The site's name on the server, such as <c>orders</c>: lowercase letters, digits, and hyphens, starting with a letter.
    /// </param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="site"/> is not such a name.</exception>
    /// <remarks>
    /// <para>
    /// Run it with <c>aspire do pack-&lt;site&gt;</c>. It needs Docker or Podman. The file holds
    /// <c>docker-compose.yaml</c>; <c>images.env</c>, with a line such as <c>ORDERS_API_IMAGE=orders-api:…</c> for each
    /// image that the app host builds; and <c>images.tar</c>, which <c>docker load</c> reads. Other images, such as
    /// Postgres, are not in it, and the server pulls them.
    /// </para>
    /// <para>
    /// The step asks for no parameter and packs no value of one, so it can run where no secret is. The server keeps the
    /// settings that the Compose file names. An image whose build uses a parameter still needs that parameter's value.
    /// </para>
    /// <para>
    /// Before it builds an image, the step <c>check-&lt;site&gt;</c> reads the Compose file. It fails, and names every
    /// problem, if a service:
    /// </para>
    /// <list type="bullet">
    /// <item><description>or its container has a name that does not start with <c>&lt;site&gt;-</c>, which another site could have;</description></item>
    /// <item><description>takes a port on the host, which Docker opens past the server's firewall;</description></item>
    /// <item><description>has no memory limit;</description></item>
    /// <item><description>mounts the shared proxy's volume, or a file that is not in <c>/srv/&lt;site&gt;/</c> or that it can write;</description></item>
    /// <item><description>logs with a driver other than <c>journald</c>, if it sets one;</description></item>
    /// <item><description>sets anything that could reach past the site, such as <c>privileged</c> or <c>network_mode</c>.</description></item>
    /// </list>
    /// <para>
    /// It also fails if the file names another project, if a network or volume is not the site's own, or if the shared proxy
    /// could not tell which service to send visitors to. The server must make the same checks, because it can be sent a file
    /// that was not packed here, and it alone knows what the settings hold.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<DockerComposeEnvironmentResource> WithPackStep(
        this IResourceBuilder<DockerComposeEnvironmentResource> compose, string site)
    {
        // Checked in either mode, so a mistake shows on the first run, not on the first deploy.
        if (!SiteName.IsMatch(site))
        {
            throw new ArgumentException(
                $"The site's name is '{site}'; expected lowercase letters, digits, and hyphens, starting with a letter, such as 'orders'.", nameof(site));
        }

        var builder = compose.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return compose;
        }

        builder.Services.AddAppHostServices();
        var check = $"check-{site}";
        var pack = $"pack-{site}";

        // Read once the file is written, so that what the app host changes in it after this call counts too.
        ComposeFile? written = null;
        compose.ConfigureComposeFile(file => written = file);

        return compose
            .WithPipelineStepFactory(context => (IEnumerable<PipelineStep>)
            [
                new PipelineStep
                {
                    Name = check,
                    Description = $"Checks that a server with several sites can run the Compose file of {site}.",
                    Action = _ =>
                    {
                        Check(Written(written), site);
                        return Task.CompletedTask;
                    },
                    Resource = context.Resource,
                    DependsOnSteps = [WellKnownPipelineSteps.Publish],
                },
                new PipelineStep
                {
                    Name = pack,
                    Description = $"Packs the Compose file and the images of {site} into {ArchiveName}.",
                    Action = step => step.Services.GetRequiredService<ISitePacker>().PackAsync(step, compose.Resource, Written(written)),
                    Resource = context.Resource,
                    DependsOnSteps = [check, WellKnownPipelineSteps.Build],
                },
            ])
            .WithPipelineConfiguration(context =>
            {
                if (context.Services.GetRequiredService<IOptions<PipelineOptions>>().Value.Step != pack)
                {
                    return;
                }

                // Aspire otherwise asks for every parameter before it builds, and keeps the answers for the next deploy.
                context.Steps.Single(step => step.Name == WellKnownPipelineSteps.ProcessParameters).RequiredBySteps.Clear();

                // So that a file the server would refuse is reported in seconds, not after the images are built.
                foreach (var build in context.Steps.Where(step => step.Tags.Contains(WellKnownPipelineTags.BuildCompute)))
                {
                    build.DependsOn(check);
                }
            });
    }

    private static ComposeFile Written(ComposeFile? file) =>
        file ?? throw new InvalidOperationException("The Compose file is not written yet; expected the publish step to have run.");

    private static void Check(ComposeFile file, string site)
    {
        var problems = ServerRules.Problems(file, site);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException($"The Compose file of '{site}' is not one for a server with several sites. {string.Join(' ', problems)}");
        }
    }

    [GeneratedRegex("^[a-z][a-z0-9-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SiteName { get; }
}
