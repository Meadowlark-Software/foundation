using System.Text;

namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Represents a console that reads given input and records what is written, for tests.</summary>
public sealed class InMemoryConsole : IConsole, IDisposable
{
    private readonly Lock _gate = new();
    private readonly StringBuilder _transcript = new();
    private readonly TranscribedWriter _out;
    private readonly TranscribedWriter _error;
    private readonly StringReader _in;

    /// <summary>Initializes a new instance of the <see cref="InMemoryConsole"/> class with no input.</summary>
    public InMemoryConsole()
        : this(string.Empty)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="InMemoryConsole"/> class with the specified input.</summary>
    /// <param name="input">The text that standard input reads.</param>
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

    /// <summary>Gets a value indicating whether standard output is redirected. The default is <see langword="false"/>.</summary>
    public bool IsOutputRedirected { get; init; }

    /// <summary>Gets a value indicating whether standard error is redirected. The default is <see langword="false"/>.</summary>
    public bool IsErrorRedirected { get; init; }

    /// <summary>Gets a value indicating whether standard input is redirected. The default is <see langword="false"/>.</summary>
    public bool IsInputRedirected { get; init; }

    /// <summary>Gets the text written to standard output so far.</summary>
    public string Written => _out.ToString();

    /// <summary>Gets the text written to standard error so far.</summary>
    public string ErrorWritten => _error.ToString();

    /// <summary>Gets the text written to standard output and standard error so far, in the order it was written.</summary>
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

    /// <summary>Represents a writer for one stream that also appends to the transcript both streams share.</summary>
    /// <remarks>
    /// Every other write method of <see cref="StringWriter"/> calls one of these three. The transcript is locked because
    /// output and errors can be written from different threads.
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
