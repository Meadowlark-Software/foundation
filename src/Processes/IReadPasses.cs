namespace Meadowlark.Foundation.Processes;

/// <summary>Defines a memory reader that can reuse the bytes it read within one pass of reads.</summary>
/// <remarks>A reader that reuses nothing does not implement this interface. Outside a pass, nothing is reused.</remarks>
public interface IReadPasses
{
    /// <summary>Starts a pass, or joins the pass in progress.</summary>
    /// <returns>A scope that ends the caller's part in the pass when disposed.</returns>
    /// <remarks>
    /// <para>
    /// Within a pass, a read can return bytes from an earlier read of the same page, and
    /// <see cref="IMemoryReader.IsMapped"/> can answer from it. Make a read that must see current memory, such as a check
    /// before a click, outside any pass.
    /// </para>
    /// <para>
    /// A pass begun inside another joins it, and the pass ends when every scope is disposed. Disposing a scope twice
    /// counts once. A scope that is never disposed keeps its pass, and what it read, for the reader's lifetime.
    /// </para>
    /// </remarks>
    IDisposable BeginPass();
}
