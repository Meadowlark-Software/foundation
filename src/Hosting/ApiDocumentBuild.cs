using System.Reflection;

namespace Meadowlark.Foundation.Hosting;

// Static because registration methods ask it before any container exists.

/// <summary>Provides a value indicating whether this process is the build that writes an API's OpenAPI document.</summary>
/// <remarks>
/// <c>Microsoft.Extensions.ApiDescription.Server</c> writes the document by running the API's <c>Program.cs</c> in its
/// own tool, which starts the host with no server to read the endpoints. That process has no database or secrets, so code
/// that would reach outside the process at startup checks <see cref="IsRunning"/> first. The tool is detected by its
/// entry assembly, because it loads the API's assembly into its own process.
/// </remarks>
public static class ApiDocumentBuild
{
    /// <summary>The name of the entry assembly of the tool that writes the document.</summary>
    internal const string ToolAssemblyName = "GetDocument.Insider";

    /// <summary>Gets a value indicating whether this process is the build that writes the API's OpenAPI document.</summary>
    public static bool IsRunning { get; } = IsTool(Assembly.GetEntryAssembly()?.GetName().Name);

    /// <summary>Determines whether <paramref name="entryAssemblyName"/> is the entry assembly of the tool that writes the document.</summary>
    internal static bool IsTool(string? entryAssemblyName) => string.Equals(entryAssemblyName, ToolAssemblyName, StringComparison.Ordinal);
}
