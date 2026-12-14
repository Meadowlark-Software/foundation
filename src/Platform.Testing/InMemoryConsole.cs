using System.Text;

namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>A console that reads given input and keeps what is written, for tests.</summary>
public sealed class InMemoryConsole : IConsole, IDisposable
{
    private readonly Lock _gate = new();
    private readonly StringBuilder _transcript = new();
    private readonly TranscribedWriter _out;
    private readonly TranscribedWriter _error;
    private readonly StringReader _in;

    /// <summary>Creates a console with no input.</summary>
    public InMemoryConsole()
        : this(string.Empty)
    {
    }

    /// <summary>Creates a console whose standard input reads <paramref name="input"/>.</summary>
    public InMemoryConsole(string input)
    {
        _out = new TranscribedWriter(_transcript, _gate);
        _error = new TranscribedWriter(_transcript, _gate);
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

    /// <summary>Everything written to standard output and standard error so far, in the order it was written.</summary>
    public string Transcript
    {
        get
        {
            lock (_gate)
            {
                return _transcript.ToString();
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _out.Dispose();
        _error.Dispose();
        _in.Dispose();
    }

    /// <summary>Keeps what is written to one stream, and adds it to the transcript both streams share.</summary>
    /// <remarks>
    /// Every other method of a writer derived from <see cref="StringWriter"/> comes down to one of these three. The
    /// transcript is locked because output and errors may be written from different threads.
    /// </remarks>
    private sealed class TranscribedWriter : StringWriter
    {
        private readonly StringBuilder _transcript;
        private readonly Lock _gate;

        public TranscribedWriter(StringBuilder transcript, Lock gate)
        {
            _transcript = transcript;
            _gate = gate;
        }

        public override void Write(char value)
        {
            lock (_gate)
            {
                base.Write(value);
                _transcript.Append(value);
            }
        }

        public override void Write(char[] buffer, int index, int count)
        {
            lock (_gate)
            {
                base.Write(buffer, index, count);
                _transcript.Append(buffer, index, count);
            }
        }

        public override void Write(string? value)
        {
            lock (_gate)
            {
                base.Write(value);
                _transcript.Append(value);
            }
        }
    }
}
