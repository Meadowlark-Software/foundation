namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>The facts an <see cref="InMemoryEnvironment"/> reports.</summary>
public sealed record InMemoryEnvironmentOptions
{
    /// <summary>The environment variables; their comparer decides whether names are case-sensitive.</summary>
    public IReadOnlyDictionary<string, string> Variables { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>The current directory.</summary>
    public string CurrentDirectory { get; init; } = OperatingSystem.IsWindows() ? @"C:\" : "/";

    /// <summary>The temporary directory, which the environment reports with a trailing directory separator.</summary>
    public string TempDirectory { get; init; } = OperatingSystem.IsWindows() ? @"C:\Temp\" : "/tmp/";

    /// <summary>Special folder paths; a folder missing here is reported as an empty string.</summary>
    public IReadOnlyDictionary<Environment.SpecialFolder, string> Folders { get; init; } =
        new Dictionary<Environment.SpecialFolder, string>();
}
