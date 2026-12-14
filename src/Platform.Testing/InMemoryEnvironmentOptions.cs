namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>The facts an <see cref="InMemoryEnvironment"/> reports.</summary>
public sealed record InMemoryEnvironmentOptions
{
    /// <summary>The environment variables; their comparer decides whether names are case-sensitive.</summary>
    public IReadOnlyDictionary<string, string> Variables { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>The current directory.</summary>
    public string CurrentDirectory { get; init; } = OperatingSystem.IsWindows() ? @"C:\" : "/";

    /// <summary>The directory the application's own files are in, which the environment reports with a trailing directory separator.</summary>
    public string BaseDirectory { get; init; } = OperatingSystem.IsWindows() ? @"C:\App\" : "/app/";

    /// <summary>The temporary directory, which the environment reports with a trailing directory separator.</summary>
    public string TempDirectory { get; init; } = OperatingSystem.IsWindows() ? @"C:\Temp\" : "/tmp/";

    /// <summary>Special folder paths; a folder missing here is reported as an empty string.</summary>
    public IReadOnlyDictionary<Environment.SpecialFolder, string> Folders { get; init; } =
        new Dictionary<Environment.SpecialFolder, string>();

    /// <summary>The process's ID.</summary>
    public int ProcessId { get; init; } = 1;

    /// <summary>How many logical processors the process may use; one unless set, so a test does not depend on its machine.</summary>
    public int ProcessorCount { get; init; } = 1;

    /// <summary>Whether the process is a 64-bit one, as it is unless set.</summary>
    public bool Is64BitProcess { get; init; } = true;
}
