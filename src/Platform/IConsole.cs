namespace Meadowlark.Foundation.Platform;

/// <summary>Provides access to the process's standard input, output, and error streams.</summary>
/// <remarks>Use it for what a command-line tool tells its user, such as its usage; write diagnostics to <c>ILogger</c>.</remarks>
public interface IConsole
{
    /// <summary>Gets the standard output stream.</summary>
    TextWriter Out { get; }

    /// <summary>Gets the standard error stream.</summary>
    TextWriter Error { get; }

    /// <summary>Gets the standard input stream.</summary>
    TextReader In { get; }

    /// <summary>Gets a value indicating whether standard output is redirected to a file or pipe.</summary>
    bool IsOutputRedirected { get; }

    /// <summary>Gets a value indicating whether standard error is redirected to a file or pipe.</summary>
    bool IsErrorRedirected { get; }

    /// <summary>Gets a value indicating whether standard input is redirected from a file or pipe.</summary>
    bool IsInputRedirected { get; }
}
