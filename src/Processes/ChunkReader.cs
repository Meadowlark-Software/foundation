namespace Meadowlark.Foundation.Processes;

/// <summary>
/// Reads one planned chunk of a region into <paramref name="destination"/>, or reports that it could
/// not be read.
/// </summary>
/// <param name="offset">How far the chunk starts into the region.</param>
/// <param name="destination">Exactly the chunk's bytes; every one of them must be filled on success.</param>
/// <returns>Whether the whole chunk was read.</returns>
/// <remarks>
/// An unreadable chunk is reported, not thrown, so the caller can tell "not there" from "never looked".
/// </remarks>
public delegate bool ChunkReader(long offset, Span<byte> destination);
