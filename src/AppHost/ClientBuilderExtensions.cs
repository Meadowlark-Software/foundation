using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.JavaScript;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>Provides extension methods that add a JavaScript client a service serves from its own origin.</summary>
public static class ClientBuilderExtensions
{
    /// <summary>The directory in the service's container that the client's build is copied to.</summary>
    internal const string WebRoot = "./wwwroot";

    /// <summary>The directory in which Aspire's Dockerfile for a JavaScript app keeps the app and its build.</summary>
    internal const string ImageAppDirectory = "/app";

    internal const string PortVariable = "PORT";

    /// <summary>Adds a JavaScript client that the service serves from its own origin.</summary>
    /// <param name="service">The service, which serves the client's files, as <c>UseWebDefaults</c> and <c>MapApi</c> do.</param>
    /// <param name="name">The client's resource name, such as <c>orders-client</c>.</param>
    /// <param name="appDirectory">The client's directory, which holds its <c>package.json</c>, relative to the app host's directory.</param>
    /// <param name="buildDirectory">
    /// The directory the client's <c>build</c> script writes its files to, relative to <paramref name="appDirectory"/>, such
    /// as <c>dist/orders-app/browser</c> for Angular or <c>dist</c> for Vite and Astro.
    /// </param>
    /// <param name="options">The options that override the defaults, or <see langword="null"/> to use the defaults.</param>
    /// <param name="configureClient">
    /// The action that adds settings to the client, such as an environment variable its development server reads, or
    /// <see langword="null"/> to add none. It runs after the defaults and <paramref name="options"/> are applied.
    /// </param>
    /// <returns>The service's resource builder, so settings chained after this call go to the service.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="buildDirectory"/> is empty, is rooted, or contains a <c>.</c> or <c>..</c> segment.
    /// </exception>
    /// <remarks>
    /// <para>
    /// When the app host runs, the client's development server runs as <paramref name="name"/> with
    /// <see cref="ClientOptions.RunScript"/>, on an external HTTP endpoint whose port it gets in <c>PORT</c>. It starts
    /// after the service unless <see cref="ClientOptions.WaitsForService"/> is <see langword="false"/>, and gets the
    /// service's address from service discovery, such as <c>services__orders-api__http__0</c>.
    /// </para>
    /// <para>
    /// When the app host publishes, the client is built in a Node.js image with <c>npm ci</c> and <c>npm run build</c>,
    /// and <paramref name="buildDirectory"/> is copied into the service's image as <c>wwwroot</c>, which
    /// <c>Meadowlark.Foundation.Web</c> serves. The client itself is not deployed: <paramref name="configureClient"/>
    /// runs, but the environment variables and endpoints it adds are not published. The Node.js version is the one the
    /// client's <c>.nvmrc</c>, <c>.node-version</c>, or <c>package.json</c> names. An app host that runs without the
    /// development server must still call this method when it publishes; otherwise, the service's image has no client.
    /// Keep <c>node_modules/</c> and build folders out of the image with a <c>.dockerignore</c> in the client's
    /// directory.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<DotnetProjectResource> WithClient(
        this IResourceBuilder<DotnetProjectResource> service,
        string name,
        string appDirectory,
        string buildDirectory,
        ClientOptions? options = null,
        Action<IResourceBuilder<JavaScriptAppResource>>? configureClient = null)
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
            if (options.WaitsForService)
            {
                server.WaitFor(service);
            }

            configureClient?.Invoke(server);
            return service;
        }

        // Aspire rejects a run script other than its default when the app has its own Dockerfile. Nothing runs the
        // published image, so no script is passed.
        var client = builder
            .AddJavaScriptApp(name, appDirectory)
            .WithAnnotation(new ContainerFilesSourceAnnotation { SourcePath = $"{ImageAppDirectory}/{build}" }, ResourceAnnotationMutationBehavior.Replace);
        if (options.PublishDockerfile is { } dockerfile)
        {
            var context = options.PublishContext ?? appDirectory;
            client.WithAnnotation(
                new DockerfileBuildAnnotation(
                    Path.GetFullPath(context, builder.AppHostDirectory), Path.GetFullPath(dockerfile, builder.AppHostDirectory), stage: null)
                {
                    // Aspire deploys an image with an entry point as an app. This one only holds files for the service's
                    // image, as the one Aspire's own Dockerfile builds does.
                    HasEntrypoint = false,
                },
                ResourceAnnotationMutationBehavior.Replace);
        }

        configureClient?.Invoke(client);
        return service.PublishWithContainerFiles(client, WebRoot);
    }

    // Returns the path inside the image's app directory, with forward slashes. A mistyped path fails here instead of as
    // a missing folder when the service's image is built.
    private static string BuildPath(string buildDirectory)
    {
        var segments = buildDirectory.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || Path.IsPathRooted(buildDirectory) || segments.Any(segment => segment is "." or ".."))
        {
            throw new ArgumentException(
                $"'{buildDirectory}' is not a directory inside the client's directory. Use a relative path without '.' or '..', such as 'dist/app/browser'.",
                nameof(buildDirectory));
        }

        return string.Join('/', segments);
    }
}
