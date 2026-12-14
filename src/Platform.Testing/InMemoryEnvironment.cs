namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>An environment that reports fixed facts, for tests.</summary>
public sealed class InMemoryEnvironment : IEnvironment
{
    private readonly InMemoryEnvironmentOptions _options;

    /// <summary>Creates an environment with no variables and the default directories and process facts.</summary>
    public InMemoryEnvironment()
        : this(new InMemoryEnvironmentOptions())
    {
    }

    /// <summary>Creates an environment reporting the given facts.</summary>
    public InMemoryEnvironment(InMemoryEnvironmentOptions options)
    {
        _options = options;
    }

    /// <inheritdoc/>
    public string? GetVariable(string name) => _options.Variables.GetValueOrDefault(name);

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> GetVariables() => _options.Variables;

    /// <inheritdoc/>
    public string CurrentDirectory => _options.CurrentDirectory;

    /// <inheritdoc/>
    public string BaseDirectory => EndingInSeparator(_options.BaseDirectory);

    /// <inheritdoc/>
    public string TempDirectory => EndingInSeparator(_options.TempDirectory);

    /// <inheritdoc/>
    public string GetFolderPath(Environment.SpecialFolder folder) => _options.Folders.GetValueOrDefault(folder, string.Empty);

    /// <inheritdoc/>
    public int ProcessId => _options.ProcessId;

    /// <inheritdoc/>
    public int ProcessorCount => _options.ProcessorCount;

    /// <inheritdoc/>
    public bool Is64BitProcess => _options.Is64BitProcess;

    private static string EndingInSeparator(string directory) =>
        Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar;
}
