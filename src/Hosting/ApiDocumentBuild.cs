using System.Reflection;

namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// Whether this process is the build writing an API's OpenAPI document, which
/// <c>Microsoft.Extensions.ApiDescription.Server</c> does by running the API's <c>Program.cs</c> inside its own tool and
/// starting the host, with no server and nothing listening, to read the endpoints. That build has no database and none
/// of the API's secrets, and must reach nothing, so the packages that would keep it away from what a deployed API uses:
/// this package runs no scheduled job, and <c>Meadowlark.Foundation.Persistence.Postgres</c> connects to no database.
/// </summary>
/// <remarks>
/// Static because registration methods ask it before any container exists. The tool is known by its entry assembly,
/// which it fixes: it loads the API's assembly into its own process, so no setting of the API can say it.
/// </remarks>
public static class ApiDocumentBuild
{
    /// <summary>The name of the entry assembly of the tool that writes the document.</summary>
    internal const string ToolAssemblyName = "GetDocument.Insider";

    /// <summary>Whether this process is the build writing the API's OpenAPI document.</summary>
    public static bool IsRunning { get; } = IsTool(Assembly.GetEntryAssembly()?.GetName().Name);

    /// <summary>Whether <paramref name="entryAssemblyName"/> is the entry assembly of the tool that writes the document.</summary>
    internal static bool IsTool(string? entryAssemblyName) => string.Equals(entryAssemblyName, ToolAssemblyName, StringComparison.Ordinal);
}
