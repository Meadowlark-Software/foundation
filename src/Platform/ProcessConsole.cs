// This type is the one place the banned console API is allowed: it is the console everything else injects.
#pragma warning disable RS0030

namespace Meadowlark.Foundation.Platform;

/// <summary>The current process's standard streams.</summary>
public sealed class ProcessConsole : IConsole
{
    /// <inheritdoc/>
    public TextWriter Out => Console.Out;

    /// <inheritdoc/>
    public TextWriter Error => Console.Error;

    /// <inheritdoc/>
    public TextReader In => Console.In;
}
