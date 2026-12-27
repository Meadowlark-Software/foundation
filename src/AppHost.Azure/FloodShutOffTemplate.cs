using System.Globalization;

namespace Meadowlark.Foundation.AppHost.Azure;

// Static because it holds only pure functions of the options and a template that never changes.

/// <summary>Provides the Bicep template of a container app's flood shut-off, with the app's name and limits filled in.</summary>
internal static class FloodShutOffTemplate
{
    private const string ResourceName = "FloodShutOff.bicep";
    private const double BytesInGb = 1_000_000_000;

    /// <summary>Gets the template with a default for every parameter, so that it is applied with none.</summary>
    public static string For(string appName, FloodShutOffOptions options)
    {
        using var stream = typeof(FloodShutOffTemplate).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The assembly has no embedded resource '{ResourceName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd()
            .WithDefault("param appName string", Text(appName))
            .WithDefault("param maxBytesSent int", Bytes(options.MaxSentInGb))
            .WithDefault("param maxRequests int", Number(options.MaxRequests))
            .WithDefault("param actionGroupName string", Text(options.ActionGroupName ?? ""))
            .WithDefault("param warnAtBytesSent int", Bytes(options.WarnAtSentInGb ?? 0))
            .WithDefault("param warnAtRequests int", Number(options.WarnAtRequests ?? 0));
    }

    private static string WithDefault(this string template, string declaration, string value) =>
        template.Contains(declaration, StringComparison.Ordinal)
            ? template.Replace(declaration, $"{declaration} = {value}", StringComparison.Ordinal)
            : throw new InvalidOperationException($"The template '{ResourceName}' does not declare '{declaration}'.");

    // Rounded up, so that a limit is never 0, which means no warning.
    private static string Bytes(double gb) => Number((long)Math.Ceiling(gb * BytesInGb));

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(string value) =>
        $"'{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal).Replace("${", "\\${", StringComparison.Ordinal)}'";
}
