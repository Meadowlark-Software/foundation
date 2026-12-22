namespace Meadowlark.Foundation.Platform;

/// <summary>Provides access to the process's environment variables, well-known directories, and properties.</summary>
public interface IEnvironment
{
    /// <summary>Gets the value of an environment variable.</summary>
    /// <param name="name">The name of the variable.</param>
    /// <returns>The variable's value, or <see langword="null"/> if it is not set.</returns>
    /// <remarks>Names are case-insensitive on Windows and case-sensitive elsewhere.</remarks>
    string? GetVariable(string name);

    /// <summary>Gets all environment variables.</summary>
    /// <returns>The variables, keyed by name.</returns>
    IReadOnlyDictionary<string, string> GetVariables();

    /// <summary>Gets the directory that relative paths resolve against.</summary>
    string CurrentDirectory { get; }

    /// <summary>Gets the directory that contains the application's files, ending in a directory separator.</summary>
    /// <remarks>Unlike <see cref="CurrentDirectory"/>, it does not depend on where the process was started.</remarks>
    string BaseDirectory { get; }

    /// <summary>Gets the directory for temporary files, ending in a directory separator.</summary>
    string TempDirectory { get; }

    /// <summary>Gets the path of a special folder.</summary>
    /// <param name="folder">The folder to get.</param>
    /// <returns>The folder's path, or an empty string if the platform does not have it.</returns>
    string GetFolderPath(Environment.SpecialFolder folder);

    /// <summary>Gets the ID of the current process.</summary>
    int ProcessId { get; }

    /// <summary>Gets the number of logical processors available to the process.</summary>
    int ProcessorCount { get; }

    /// <summary>Gets a value indicating whether the current process is a 64-bit process.</summary>
    bool Is64BitProcess { get; }

    /// <summary>Gets the path of the executable that started the current process, or <see langword="null"/> if it is not available.</summary>
    string? ProcessPath { get; }

    /// <summary>Gets a value indicating whether the operating system is 64-bit.</summary>
    bool Is64BitOperatingSystem { get; }

    /// <summary>Gets the operating system's platform and version.</summary>
    OperatingSystem OsVersion { get; }

    /// <summary>Gets the machine's name.</summary>
    string MachineName { get; }

    /// <summary>Gets the name of the user the current process runs as.</summary>
    string UserName { get; }

    /// <summary>Gets the network domain of the user the current process runs as, or the machine's name if there is none.</summary>
    string UserDomainName { get; }
}
