namespace Meadowlark.Foundation.Processes;

/// <summary>A memory reader that can reuse its region checks and the bytes it read within one pass of reads.</summary>
/// <remarks>
/// A capability: a reader that checks and reads every time does not implement it. Outside a pass nothing is reused.
/// </remarks>
public interface IReadPasses
{
    /// <summary>Starts a pass, which lasts until the returned scope is disposed or the next pass begins.</summary>
    /// <remarks>
    /// Within a pass a region found readable is trusted, and memory read once is answered again from what was read, so
    /// a pass sees memory as of its first read of each page. One snapshot is one pass: a read between snapshots, such
    /// as a check before a click, must see fresh memory.
    /// </remarks>
    IDisposable BeginPass();
}
