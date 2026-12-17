namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a method that reads one chunk of a region.</summary>
/// <param name="offset">The offset in the region where the chunk starts.</param>
/// <param name="destination">The buffer for the chunk's bytes, exactly as long as the chunk; fill all of it on success.</param>
/// <returns><see langword="true"/> if the whole chunk was read; otherwise, <see langword="false"/>.</returns>
/// <remarks>
/// Return <see langword="false"/> for an unreadable chunk instead of throwing, so the caller can tell "not there" from
/// "never read".
/// </remarks>
public delegate bool ChunkReader(long offset, Span<byte> destination);
