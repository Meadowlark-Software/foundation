namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>A console that reads given input and keeps what is written, for tests.</summary>
public sealed class InMemoryConsole : IConsole, IDisposable
{
    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();
    private readonly StringReader _in;

    /// <summary>Creates a console with no input.</summary>
    public InMemoryConsole()
        : this(string.Empty)
    {
    }

    /// <summary>Creates a console whose standard input reads <paramref name="input"/>.</summary>
    public InMemoryConsole(string input)
    {
        _in = new StringReader(input);
    }

    /// <inheritdoc/>
    public TextWriter Out => _out;

    /// <inheritdoc/>
    public TextWriter Error => _error;

    /// <inheritdoc/>
    public TextReader In => _in;

    /// <inheritdoc/>
    /// <remarks>False unless set, as for a terminal.</remarks>
    public bool IsOutputRedirected { get; init; }

    /// <inheritdoc/>
    /// <remarks>False unless set, as for a terminal.</remarks>
    public bool IsErrorRedirected { get; init; }

    /// <inheritdoc/>
    /// <remarks>False unless set, as for a terminal.</remarks>
    public bool IsInputRedirected { get; init; }

    /// <summary>Everything written to standard output so far.</summary>
    public string Written => _out.ToString();

    /// <summary>Everything written to standard error so far.</summary>
    public string ErrorWritten => _error.ToString();

    /// <inheritdoc/>
    public void Dispose()
    {
        _out.Dispose();
        _error.Dispose();
        _in.Dispose();
    }
}
