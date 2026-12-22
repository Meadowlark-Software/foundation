// Only this type may use the banned environment APIs, because everything else injects it.
#pragma warning disable RS0030

using System.Collections;

namespace Meadowlark.Foundation.Platform;

/// <summary>Provides access to the current process's environment.</summary>
public sealed class ProcessEnvironment : IEnvironment
{
    /// <inheritdoc/>
    public string? GetVariable(string name) => Environment.GetEnvironmentVariable(name);

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> GetVariables()
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var variables = new Dictionary<string, string>(comparer);
        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            variables[(string)entry.Key] = (string?)entry.Value ?? string.Empty;
        }

        return variables;
    }

    /// <inheritdoc/>
    public string CurrentDirectory => Environment.CurrentDirectory;

    /// <inheritdoc/>
    public string BaseDirectory => AppContext.BaseDirectory;

    /// <inheritdoc/>
    public string TempDirectory => Path.GetTempPath();

    /// <inheritdoc/>
    public string GetFolderPath(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);

    /// <inheritdoc/>
    public int ProcessId => Environment.ProcessId;

    /// <inheritdoc/>
    public int ProcessorCount => Environment.ProcessorCount;

    /// <inheritdoc/>
    public bool Is64BitProcess => Environment.Is64BitProcess;

    /// <inheritdoc/>
    public string? ProcessPath => Environment.ProcessPath;

    /// <inheritdoc/>
    public bool Is64BitOperatingSystem => Environment.Is64BitOperatingSystem;

    /// <inheritdoc/>
    public OperatingSystem OsVersion => Environment.OSVersion;

    /// <inheritdoc/>
    public string MachineName => Environment.MachineName;

    /// <inheritdoc/>
    public string UserName => Environment.UserName;

    /// <inheritdoc/>
    public string UserDomainName => Environment.UserDomainName;
}
