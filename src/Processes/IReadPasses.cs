namespace Meadowlark.Foundation.Processes;

/// <summary>Defines a memory reader that can reuse its region checks and the bytes it read within one pass of reads.</summary>
/// <remarks>A reader that checks and reads every time does not implement this interface. Outside a pass nothing is reused.</remarks>
public interface IReadPasses
{
    /// <summary>Starts a pass, or joins the pass in progress.</summary>
    /// <returns>A scope that ends the caller's part in the pass when disposed.</returns>
    /// <remarks>
    /// <para>
    /// Within a pass a region found readable is trusted, and memory read once is answered from what was read, so a pass
    /// sees memory as of its first read of each page. Make a read that must see current memory, such as a check before a
    /// click, outside any pass.
    /// </para>
    /// <para>
    /// A pass begun inside another joins it, and the pass ends when every scope is disposed. Disposing a scope twice
    /// counts once. A scope that is never disposed keeps its pass, and what it read, for the reader's lifetime.
    /// </para>
    /// </remarks>
    IDisposable BeginPass();
}
