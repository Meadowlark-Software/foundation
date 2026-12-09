using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.JavaScript;

namespace Meadowlark.Foundation.AppHost;

/// <summary>A JavaScript client that a service serves from its own origin.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class ClientBuilderExtensions
{
    /// <summary>Where the client's build is copied to in the service's container, beside its own files.</summary>
    internal const string WebRoot = "./wwwroot";

    /// <summary>Where Aspire's Dockerfile for a JavaScript app keeps the app, and so its build.</summary>
    internal const string ImageAppDirectory = "/app";

    internal const string PortVariable = "PORT";

    /// <summary>
    /// Gives a service its client, from the same origin. Run here, the client's development server runs as
    /// <paramref name="name"/> with <see cref="ClientOptions.RunScript"/>, after the service starts unless
    /// <see cref="ClientOptions.WaitsForService"/> is false, on an external HTTP
    /// endpoint whose port it is told in <c>PORT</c>, and with the service's address, so it can pass the API's paths on.
    /// Published, the client is built in a Node.js image, with <c>npm ci</c> and <c>npm run build</c>, and
    /// <paramref name="buildDirectory"/> is copied into the service's image as <c>wwwroot</c>, which
    /// <c>Meadowlark.Foundation.Web</c> serves; no development server is published.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Run, the client gets the service's address as Aspire's service discovery gives it, such as
    /// <c>services__orders-api__http__0</c>. Settings the app host adds to the returned builder reach the development
    /// server; published, the client is not deployed, so they reach nothing. An app host that runs without the
    /// development server, such as for tests that need only the API, calls this only when it publishes or wants the
    /// server: published, the call is what puts the client in the service's image.
    /// </para>
    /// <para>
    /// The service's image is built from its project and the client's files copied over it, so the client is in every
    /// image Aspire builds for the service, for Azure Container Apps and Docker Compose alike. The Node.js version is the
    /// one the client's <c>.nvmrc</c>, <c>.node-version</c> or <c>package.json</c> names, as Aspire reads them.
    /// </para>
    /// </remarks>
    /// <param name="service">The service, which serves the client's files, as <c>UseWebDefaults</c> and <c>MapApi</c> do.</param>
    /// <param name="name">The client's resource name, such as <c>orders-client</c>.</param>
    /// <param name="appDirectory">The client's directory, which holds its <c>package.json</c>, relative to the app host's directory.</param>
    /// <param name="buildDirectory">
    /// Where the client's <c>build</c> script writes the files to serve, relative to <paramref name="appDirectory"/>, such
    /// as <c>dist/orders-app/browser</c> for Angular or <c>dist</c> for Vite and Astro.
    /// </param>
    /// <param name="options">Where the client departs from the defaults; none unless given.</param>
    /// <returns>The client, for the settings its development server needs.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="buildDirectory"/> is empty, rooted or leaves the client's directory.
    /// </exception>
    public static IResourceBuilder<JavaScriptAppResource> WithClient(
        this IResourceBuilder<DotnetProjectResource> service, string name, string appDirectory, string buildDirectory, ClientOptions? options = null)
    {
        options ??= new ClientOptions();
        var build = BuildPath(buildDirectory);
        var builder = service.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            var server = builder
                .AddJavaScriptApp(name, appDirectory, options.RunScript)
                .WithReference(service)
                .WithHttpEndpoint(port: options.DevServerPort, env: PortVariable)
                .WithExternalHttpEndpoints();
            return options.WaitsForService ? server.WaitFor(service) : server;
        }

        // Aspire's check of the image refuses a run script other than its own default beside a Dockerfile of the app's
        // own, and nothing runs the published image, so it is given none.
        var client = builder
            .AddJavaScriptApp(name, appDirectory)
            .WithAnnotation(new ContainerFilesSourceAnnotation { SourcePath = $"{ImageAppDirectory}/{build}" }, ResourceAnnotationMutationBehavior.Replace);
        if (options.PublishDockerfile is { } dockerfile)
        {
            var context = options.PublishContext ?? appDirectory;
            client.WithAnnotation(
                new DockerfileBuildAnnotation(
                    Path.GetFullPath(context, builder.AppHostDirectory), Path.GetFullPath(dockerfile, builder.AppHostDirectory), stage: null),
                ResourceAnnotationMutationBehavior.Replace);
        }

        service.PublishWithContainerFiles(client, WebRoot);
        return client;
    }

    // A path inside the image's app directory, with forward slashes, so a mistyped one fails here rather than as a
    // missing folder when the service's image is built.
    private static string BuildPath(string buildDirectory)
    {
        var segments = buildDirectory.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || Path.IsPathRooted(buildDirectory) || segments.Any(segment => segment is "." or ".."))
        {
            throw new ArgumentException(
                $"The client's build directory must be a folder inside its own directory, such as \"dist/orders-app/browser\", not \"{buildDirectory}\".",
                nameof(buildDirectory));
        }

        return string.Join('/', segments);
    }
}
