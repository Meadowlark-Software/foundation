namespace Meadowlark.Foundation.Platform;

/// <summary>Reads the process's environment variables, its well-known directories and the facts of the process itself.</summary>
public interface IEnvironment
{
    /// <summary>The value of an environment variable, or null if it is not set.</summary>
    /// <remarks>Names are case-insensitive on Windows and case-sensitive elsewhere, as the operating system treats them.</remarks>
    string? GetVariable(string name);

    /// <summary>All environment variables.</summary>
    IReadOnlyDictionary<string, string> GetVariables();

    /// <summary>The directory that relative paths resolve against.</summary>
    string CurrentDirectory { get; }

    /// <summary>The directory the application's own files are in, ending in a directory separator.</summary>
    /// <remarks>Unlike <see cref="CurrentDirectory"/>, it does not depend on where the process was started from.</remarks>
    string BaseDirectory { get; }

    /// <summary>The directory for temporary files, ending in a directory separator.</summary>
    string TempDirectory { get; }

    /// <summary>The path of a special folder, or an empty string if the platform has none.</summary>
    string GetFolderPath(Environment.SpecialFolder folder);

    /// <summary>The current process's ID, as the operating system reports it.</summary>
    int ProcessId { get; }

    /// <summary>How many logical processors the process may use, such as to choose a degree of parallelism.</summary>
    int ProcessorCount { get; }

    /// <summary>Whether the current process is a 64-bit one.</summary>
    bool Is64BitProcess { get; }
}
