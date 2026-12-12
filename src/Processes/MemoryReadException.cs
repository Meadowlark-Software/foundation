namespace Meadowlark.Foundation.Processes;

/// <summary>
/// A read that did not produce the bytes it was asked for, with the address and the cause.
/// </summary>
/// <remarks>
/// There is no empty reading to return: a silently zeroed struct would pass for a reading.
/// <see cref="OsErrorCode"/> is zero when the reader refused before calling the OS.
/// </remarks>
public sealed class MemoryReadException : Exception
{
    /// <summary>A read the reader or the system refused.</summary>
    public MemoryReadException(string message, nint address, int size, int osErrorCode)
        : base(message)
    {
        Address = address;
        Size = size;
        OsErrorCode = osErrorCode;
    }

    /// <summary>A read that failed for a reason another exception gives.</summary>
    public MemoryReadException(string message, Exception innerException, nint address, int size)
        : base(message, innerException)
    {
        Address = address;
        Size = size;
        OsErrorCode = 0;
    }

    /// <summary>Where the read was attempted.</summary>
    public nint Address { get; }

    /// <summary>How many bytes it asked for; zero when no read was attempted.</summary>
    public int Size { get; }

    /// <summary>The OS-specific error code, or zero when the failure was decided in managed code.</summary>
    public int OsErrorCode { get; }
}
