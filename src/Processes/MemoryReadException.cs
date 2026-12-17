namespace Meadowlark.Foundation.Processes;

/// <summary>Represents the error that occurs when a memory read does not return every byte it requested.</summary>
public sealed class MemoryReadException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="MemoryReadException"/> class for a read the reader or the operating system refused.</summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="address">The address of the read.</param>
    /// <param name="size">The number of bytes requested, or 0 if no read was attempted.</param>
    /// <param name="osErrorCode">The operating system's error code, or 0 if the reader refused before calling it.</param>
    public MemoryReadException(string message, nint address, int size, int osErrorCode)
        : base(message)
    {
        Address = address;
        Size = size;
        OsErrorCode = osErrorCode;
    }

    /// <summary>Initializes a new instance of the <see cref="MemoryReadException"/> class for a read that failed because of another exception.</summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that caused the read to fail.</param>
    /// <param name="address">The address of the read.</param>
    /// <param name="size">The number of bytes requested, or 0 if no read was attempted.</param>
    public MemoryReadException(string message, Exception innerException, nint address, int size)
        : base(message, innerException)
    {
        Address = address;
        Size = size;
        OsErrorCode = 0;
    }

    /// <summary>Gets the address of the read.</summary>
    public nint Address { get; }

    /// <summary>Gets the number of bytes requested, or 0 if no read was attempted.</summary>
    public int Size { get; }

    /// <summary>Gets the operating system's error code, or 0 if the reader refused the read without calling the operating system.</summary>
    public int OsErrorCode { get; }
}
