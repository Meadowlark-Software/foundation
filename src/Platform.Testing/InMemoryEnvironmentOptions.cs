namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Represents the values an <see cref="InMemoryEnvironment"/> reports.</summary>
public sealed record InMemoryEnvironmentOptions
{
    /// <summary>Gets the environment variables. The default is an empty, case-sensitive dictionary.</summary>
    /// <remarks>The dictionary's comparer determines whether variable names are case-sensitive.</remarks>
    public IReadOnlyDictionary<string, string> Variables { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Gets the current directory. The default is the file system root.</summary>
    public string CurrentDirectory { get; init; } = OperatingSystem.IsWindows() ? @"C:\" : "/";

    /// <summary>
    /// Gets the application's base directory. The default is <c>C:\App\</c> on Windows and <c>/app/</c> elsewhere.
    /// </summary>
    /// <remarks>The environment adds a trailing directory separator if there is none.</remarks>
    public string BaseDirectory { get; init; } = OperatingSystem.IsWindows() ? @"C:\App\" : "/app/";

    /// <summary>
    /// Gets the temporary directory. The default is <c>C:\Temp\</c> on Windows and <c>/tmp/</c> elsewhere.
    /// </summary>
    /// <remarks>The environment adds a trailing directory separator if there is none.</remarks>
    public string TempDirectory { get; init; } = OperatingSystem.IsWindows() ? @"C:\Temp\" : "/tmp/";

    /// <summary>Gets the special folder paths. A folder not in the dictionary is reported as an empty string.</summary>
    public IReadOnlyDictionary<Environment.SpecialFolder, string> Folders { get; init; } =
        new Dictionary<Environment.SpecialFolder, string>();

    /// <summary>Gets the process ID. The default is 1.</summary>
    public int ProcessId { get; init; } = 1;

    /// <summary>Gets the number of logical processors available to the process. The default is 1.</summary>
    public int ProcessorCount { get; init; } = 1;

    /// <summary>Gets a value indicating whether the process is a 64-bit process. The default is <see langword="true"/>.</summary>
    public bool Is64BitProcess { get; init; } = true;

    /// <summary>Gets the path of the executable that started the current process, or <see langword="null"/> if it is not available. The default is <see langword="null"/>.</summary>
    public string? ProcessPath { get; init; }

    /// <summary>Gets a value indicating whether the operating system is 64-bit. The default is <see langword="true"/>.</summary>
    public bool Is64BitOperatingSystem { get; init; } = true;

    /// <summary>Gets the operating system's platform and version. The default is Unix 1.0.</summary>
    public OperatingSystem OsVersion { get; init; } = new(PlatformID.Unix, new Version(1, 0));

    /// <summary>Gets the machine's name. The default is <c>machine</c>.</summary>
    public string MachineName { get; init; } = "machine";

    /// <summary>Gets the name of the user the current process runs as. The default is <c>user</c>.</summary>
    public string UserName { get; init; } = "user";

    /// <summary>Gets the network domain of the user the current process runs as, or the machine's name if there is none. The default is <c>machine</c>.</summary>
    public string UserDomainName { get; init; } = "machine";
}
