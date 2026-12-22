namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Represents an environment that reports fixed values, for tests.</summary>
public sealed class InMemoryEnvironment : IEnvironment
{
    private readonly InMemoryEnvironmentOptions _options;

    /// <summary>Initializes a new instance of the <see cref="InMemoryEnvironment"/> class with default options.</summary>
    public InMemoryEnvironment()
        : this(new InMemoryEnvironmentOptions())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="InMemoryEnvironment"/> class with the specified options.</summary>
    /// <param name="options">The values the environment reports.</param>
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

    /// <inheritdoc/>
    public string? ProcessPath => _options.ProcessPath;

    /// <inheritdoc/>
    public bool Is64BitOperatingSystem => _options.Is64BitOperatingSystem;

    /// <inheritdoc/>
    public OperatingSystem OsVersion => _options.OsVersion;

    /// <inheritdoc/>
    public string MachineName => _options.MachineName;

    /// <inheritdoc/>
    public string UserName => _options.UserName;

    /// <inheritdoc/>
    public string UserDomainName => _options.UserDomainName;

    private static string EndingInSeparator(string directory) =>
        Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar;
}
