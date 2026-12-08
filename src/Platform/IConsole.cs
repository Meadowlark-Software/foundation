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
}
