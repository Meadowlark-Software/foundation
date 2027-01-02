using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>
/// Provides an extension method that publishes an app as one of several sites on a server, in a single call.
/// </summary>
public static class ComposeSiteBuilderExtensions
{
    /// <summary>The name of the parameter that holds the site's host name, unless the app host gives one of its own.</summary>
    public const string SiteHostParameter = "site-host";

    /// <summary>
    /// Publishes the app host to a Docker Compose file for a server that several sites share, where the shared Caddy proxy
    /// sends the site's visitors to <paramref name="service"/>. When the app host runs, adds nothing.
    /// </summary>
    /// <param name="builder">The app host's builder.</param>
    /// <param name="site">
    /// The site's name on the server, such as <c>orders</c>: lowercase letters, digits, and hyphens, starting with a letter.
    /// </param>
    /// <param name="service">The service that the proxy forwards requests to, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="siteHost">
    /// A parameter whose value is the host name the site is served at, such as <c>orders.example.com</c>. The default is
    /// <see langword="null"/>, which adds the parameter <see cref="SiteHostParameter"/>.
    /// </param>
    /// <returns>
    /// The builder of the Compose environment, <c>&lt;site&gt;-compose</c>. When the app host runs, the environment is not in
    /// the model, so changing it does nothing.
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="site"/> is not such a name.</exception>
    /// <exception cref="InvalidOperationException">
    /// The app host is publishing and <paramref name="service"/> has no <c>http</c> endpoint.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Adds a Docker Compose environment without the Aspire dashboard, and calls
    /// <see cref="ComposeEnvironmentBuilderExtensions.WithServicesRestartedUnlessStopped"/>,
    /// <see cref="ComposeEnvironmentBuilderExtensions.WithJournaldLogging"/>,
    /// <see cref="ComposePackBuilderExtensions.WithPackStep"/>, and
    /// <see cref="ComposeSharedProxyBuilderExtensions.AddCaddySite"/>, whose remarks say what each needs of the server.
    /// Resources can be added before or after this call.
    /// </para>
    /// <para>
    /// The pack step refuses a service with no memory limit, so call
    /// <see cref="ComposeMemoryBuilderExtensions.WithComposeMemoryLimit"/> on each service and job. A job that runs once and
    /// exits also needs <see cref="ComposeJobBuilderExtensions.PublishAsComposeJob"/>, and a service that reads data
    /// protection keys <see cref="CertificateDataProtectionBuilderExtensions.WithCertificateDataProtection"/>. Each does
    /// nothing when the app host runs, so none needs a condition.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<DockerComposeEnvironmentResource> AddComposeSite(
        this IDistributedApplicationBuilder builder,
        string site,
        IResourceBuilder<DotnetProjectResource> service,
        IResourceBuilder<ParameterResource>? siteHost = null)
    {
        var compose = builder.AddDockerComposeEnvironment($"{site}-compose").WithPackStep(site);
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return compose;
        }

        return compose
            .WithDashboard(false)
            .WithServicesRestartedUnlessStopped()
            .WithJournaldLogging()
            .AddCaddySite(siteHost ?? builder.AddParameter(SiteHostParameter), service);
    }
}
