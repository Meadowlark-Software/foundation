namespace Meadowlark.Foundation.Processes;

/// <summary>A memory reader that can reuse its region checks and the bytes it read within one pass of reads.</summary>
/// <remarks>
/// A capability: a reader that checks and reads every time does not implement it. Outside a pass nothing is reused.
/// </remarks>
public interface IReadPasses
{
    /// <summary>Starts a pass, or joins the one under way, until the returned scope is disposed.</summary>
    /// <remarks>
    /// <para>
    /// Within a pass a region found readable is trusted, and memory read once is answered again from what was read, so
    /// a pass sees memory as of its first read of each page. One snapshot is one pass: a read between snapshots, such
    /// as a check before a click, must see fresh memory, so it is made when no pass is under way.
    /// </para>
    /// <para>
    /// A pass begun inside another joins it, reusing what it has read, and the pass ends when every scope is disposed.
    /// Disposing a scope twice counts once. A scope that is never disposed keeps its pass, and what it read, for good.
    /// </para>
    /// </remarks>
    IDisposable BeginPass();
}
