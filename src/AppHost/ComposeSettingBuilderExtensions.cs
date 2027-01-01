using System.Text.RegularExpressions;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>Provides an extension method that gives a service a setting that only the server it runs on keeps.</summary>
public static partial class ComposeSettingBuilderExtensions
{
    /// <summary>
    /// Sets an environment variable, when the resource is published to Docker Compose, from a line of the server's settings
    /// file. Otherwise, does nothing.
    /// </summary>
    /// <typeparam name="T">The resource's type, such as a .NET project or a container.</typeparam>
    /// <param name="resource">The resource.</param>
    /// <param name="variable">The name of the environment variable, such as <c>Flags__Export</c>.</param>
    /// <param name="setting">The name of the line in the settings file, such as <c>FLAGS_EXPORT</c>.</param>
    /// <param name="defaultValue">The variable's value while the line is missing or empty. The default is an empty string.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="setting"/> is not uppercase letters, digits, and underscores, starting with a letter, or
    /// <paramref name="defaultValue"/> has a <c>$</c> or a <c>}</c>.
    /// </exception>
    /// <remarks>
    /// Use it in place of a parameter for a value that may be empty, or that is changed on the server and must outlast a
    /// deploy, such as a switch that turns a feature off. Aspire neither asks for it nor keeps it on the computer that
    /// publishes, and does not write its line to the settings file. Restart the service after a change with
    /// <c>docker compose up -d</c>.
    /// </remarks>
    public static IResourceBuilder<T> WithComposeSetting<T>(
        this IResourceBuilder<T> resource, string variable, string setting, string defaultValue = "")
        where T : IComputeResource
    {
        // Checked in either mode, so a mistake shows on the first run, not on the first deploy.
        if (!SettingName.IsMatch(setting))
        {
            throw new ArgumentException(
                $"The setting's name is '{setting}'; expected uppercase letters, digits, and underscores, starting with a letter, such as 'FLAGS_EXPORT'.",
                nameof(setting));
        }

        if (defaultValue.AsSpan().ContainsAny('$', '}'))
        {
            throw new ArgumentException($"The default of '{setting}' is '{defaultValue}'; expected no '$' and no '}}', which Compose reads.", nameof(defaultValue));
        }

        var builder = resource.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return resource;
        }

        // Decided when the app starts, because resources and bindings can be added after this call. A Compose
        // customization on a resource that is not published to Compose stops the publish.
        builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
        {
            if (PublishTarget.EnvironmentOf(resource.Resource, started.Model.Resources) is DockerComposeEnvironmentResource)
            {
                resource.WithAnnotation(new DockerComposeServiceCustomizationAnnotation((_, service) =>
                    service.Environment[variable] = $"${{{setting}:-{defaultValue}}}"));
            }

            return Task.CompletedTask;
        });

        return resource;
    }

    [GeneratedRegex("^[A-Z][A-Z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SettingName { get; }
}
