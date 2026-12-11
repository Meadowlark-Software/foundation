namespace Meadowlark.Foundation.Platform;

/// <summary>The process's standard streams, for a command-line tool to write its own output and read its input.</summary>
/// <remarks>Diagnostics go to <c>ILogger</c>; this is for what the tool says to whoever runs it, such as its usage.</remarks>
public interface IConsole
{
    /// <summary>Standard output.</summary>
    TextWriter Out { get; }

    /// <summary>Standard error.</summary>
    TextWriter Error { get; }

    /// <summary>Standard input.</summary>
    TextReader In { get; }

    /// <summary>Whether standard output goes to a file or a pipe rather than a terminal, so colors or progress would garble it.</summary>
    bool IsOutputRedirected { get; }

    /// <summary>Whether standard error goes to a file or a pipe rather than a terminal.</summary>
    bool IsErrorRedirected { get; }

    /// <summary>Whether standard input comes from a file or a pipe rather than a terminal, so no one is there to prompt.</summary>
    bool IsInputRedirected { get; }
}
