namespace Meadowlark.Foundation.Platform;

/// <summary>Reads the process's environment variables and well-known directories.</summary>
public interface IEnvironment
{
    /// <summary>The value of an environment variable, or null if it is not set.</summary>
    /// <remarks>Names are case-insensitive on Windows and case-sensitive elsewhere, as the operating system treats them.</remarks>
    string? GetVariable(string name);

    /// <summary>All environment variables.</summary>
    IReadOnlyDictionary<string, string> GetVariables();

    /// <summary>The directory that relative paths resolve against.</summary>
    string CurrentDirectory { get; }

    /// <summary>The directory for temporary files, ending in a directory separator.</summary>
    string TempDirectory { get; }

    /// <summary>The path of a special folder, or an empty string if the platform has none.</summary>
    string GetFolderPath(Environment.SpecialFolder folder);
}
