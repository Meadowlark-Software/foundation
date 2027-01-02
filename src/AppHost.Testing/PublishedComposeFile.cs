using System.Reflection;
using Aspire.Hosting;
using Aspire.Hosting.Pipelines;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;
using YamlDotNet.RepresentationModel;

namespace Meadowlark.Foundation.AppHost.Testing;

/// <summary>Represents the Docker Compose file that an app host publishes, for a test to read.</summary>
public sealed class PublishedComposeFile
{
    private const string FileName = "docker-compose.yaml";

    internal PublishedComposeFile(string text)
    {
        Text = text.ReplaceLineEndings("\n");
        Services = ServicesOf(Text);
    }

    /// <summary>Gets the whole file's text. Its lines end in <c>\n</c>.</summary>
    public string Text { get; }

    /// <summary>Gets the text of each service, without the line that names it, keyed by the service's name.</summary>
    public IReadOnlyDictionary<string, string> Services { get; }

    /// <summary>Publishes <paramref name="appHost"/> as <c>aspire publish</c> does, and reads the Compose file it writes.</summary>
    /// <param name="appHost">The app host's assembly, such as <c>typeof(Projects.AppHost).Assembly</c>.</param>
    /// <param name="site">
    /// The name that the app host gives <c>AddComposeSite</c> or <c>WithPackStep</c>, to also check that a server with
    /// several sites can run the file. The default is <see langword="null"/>, which checks nothing.
    /// </param>
    /// <param name="appHostArguments">
    /// The arguments to give the app host after those that publish it, such as <c>--Orders:Region=eu</c>. The default is
    /// <see langword="null"/>, which gives it none.
    /// </param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the published file.</returns>
    /// <exception cref="ArgumentException"><paramref name="appHost"/> has no entry point.</exception>
    /// <exception cref="DistributedApplicationException">
    /// The app host could not be published; or the file breaks a rule of the step <c>check-&lt;site&gt;</c>, and the message
    /// names every problem; or the app host has no such step.
    /// </exception>
    /// <exception cref="InvalidOperationException">The app host published no Compose file, or published several.</exception>
    /// <remarks>
    /// No image is built, and nothing is started or deployed. A value that the server's settings hold is its placeholder,
    /// such as <c>${ORDERS_POSTGRES_PASSWORD}</c>. The files that are written are deleted again, and the passwords that
    /// Aspire generates are not kept with those of real deployments.
    /// </remarks>
    public static async Task<PublishedComposeFile> PublishAsync(
        Assembly appHost, string? site = null, IReadOnlyList<string>? appHostArguments = null, CancellationToken cancellationToken = default)
    {
        var program = appHost.EntryPoint?.DeclaringType
            ?? throw new ArgumentException($"{appHost.GetName().Name} has no entry point. Pass the app host's assembly.", nameof(appHost));
        return await PublishAsync(
            async arguments => await DistributedApplicationTestingBuilder
                .CreateAsync(program, [.. arguments, .. appHostArguments ?? []], cancellationToken).ConfigureAwait(false),
            site,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Gets the names of the services whose text contains <paramref name="text"/>, in alphabetical order.</summary>
    /// <param name="text">The text to find, such as <c>${ORDERS_POSTGRES_PASSWORD}</c>. Case matters.</param>
    /// <returns>The services' names; empty if no service contains the text.</returns>
    public IReadOnlyList<string> ServicesWith(string text) =>
        [.. Services.Where(service => service.Value.Contains(text, StringComparison.Ordinal)).Select(service => service.Key).Order(StringComparer.Ordinal)];

    internal static async Task<PublishedComposeFile> PublishAsync(
        Func<string[], Task<IDistributedApplicationBuilder>> create, string? site, CancellationToken cancellationToken)
    {
        var step = site is null ? WellKnownPipelineSteps.Publish : $"check-{site}";
        var output = Directory.CreateTempSubdirectory("compose-publish-");
        try
        {
            var builder = await create(["--operation", "publish", "--step", step, "--output-path", output.FullName]).ConfigureAwait(false);
            try
            {
                builder.Services.AddSingleton<IDeploymentStateManager, NoDeploymentState>();
                var app = builder.Build();
                await using (app.ConfigureAwait(false))
                {
                    await app.RunAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                // A testing builder holds the app host's entry point, which waits for it.
                if (builder is IAsyncDisposable disposable)
                {
                    await disposable.DisposeAsync().ConfigureAwait(false);
                }
            }

            // An app host with several compute environments writes each to a folder of its own.
            var files = output.GetFiles(FileName, SearchOption.AllDirectories);
            return files is [var file]
                ? new PublishedComposeFile(await File.ReadAllTextAsync(file.FullName, cancellationToken).ConfigureAwait(false))
                : throw new InvalidOperationException($"The app host published {files.Length} files named {FileName}; expected one.");
        }
        finally
        {
            output.Delete(recursive: true);
        }
    }

    private static Dictionary<string, string> ServicesOf(string text)
    {
        var yaml = new YamlStream();
        yaml.Load(new StringReader(text));
        var root = (YamlMappingNode)yaml.Documents[0].RootNode;
        var services = (YamlMappingNode)root.Children["services"];

        // Every line from one key's to the next one's is the first one's.
        var lines = text.Split('\n');
        var starts = root.Children.Keys.Concat(services.Children.Keys).Select(key => (int)key.Start.Line).Order().ToList();
        return services.Children.Keys.ToDictionary(
            key => $"{key}",
            key =>
            {
                var start = (int)key.Start.Line;
                var end = starts.Find(line => line > start) is > 0 and var next ? next - 1 : lines.Length;
                return string.Join('\n', lines[start..end]);
            },
            StringComparer.Ordinal);
    }
}
