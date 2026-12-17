using System.Text;

// This type is the one place the banned console API is allowed: it is the console everything else injects.
#pragma warning disable RS0030

namespace Meadowlark.Foundation.Platform;

/// <summary>
/// Provides access to the current process's standard streams. Redirected output and error are written as UTF-8 without a
/// byte order mark, and flushed on every write.
/// </summary>
/// <remarks>
/// .NET writes redirected streams in the console's code page, which can corrupt characters outside it, such as a dash.
/// </remarks>
public sealed class ProcessConsole : IConsole
{
    private readonly Lazy<TextWriter> _out = new(() => Writer(Console.IsOutputRedirected, Console.Out, Console.OpenStandardOutput));
    private readonly Lazy<TextWriter> _error = new(() => Writer(Console.IsErrorRedirected, Console.Error, Console.OpenStandardError));

    /// <inheritdoc/>
    public TextWriter Out => _out.Value;

    /// <inheritdoc/>
    public TextWriter Error => _error.Value;

    /// <inheritdoc/>
    public TextReader In => Console.In;

    /// <inheritdoc/>
    public bool IsOutputRedirected => Console.IsOutputRedirected;

    /// <inheritdoc/>
    public bool IsErrorRedirected => Console.IsErrorRedirected;

    /// <inheritdoc/>
    public bool IsInputRedirected => Console.IsInputRedirected;

    // Synchronized, as Console's own writers are, since a tool may write from more than one thread. The writer lives as
    // long as the process, as Console's do, so it is never disposed.
    private static TextWriter Writer(bool redirected, TextWriter terminal, Func<Stream> open) =>
        redirected
            ? TextWriter.Synchronized(new StreamWriter(open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)) { AutoFlush = true })
            : terminal;
}
