namespace Meadowlark.Foundation.Processes;

/// <summary>Represents the division of a memory region into overlapping chunks, and which chunk owns each byte.</summary>
/// <remarks>
/// <para>
/// Each chunk owns its first <see cref="Stride"/> bytes, so each byte is owned by exactly one chunk, and only the owner
/// reports a match there.
/// </para>
/// <para>
/// <see cref="ForSpan"/> overlaps by the whole candidate span, so the chunk that owns a child's start also holds its
/// pointer to the parent.
/// </para>
/// </remarks>
public sealed record ChunkPlan
{
    private ChunkPlan(long length, int chunkSize, int overlap)
    {
        Length = length;
        ChunkSize = chunkSize;
        Overlap = overlap;
        Stride = chunkSize - overlap;

        var spans = new List<ChunkSpan>();

        for (var offset = 0L; offset < length; offset += Stride)
        {
            spans.Add(new ChunkSpan(offset, (int)Math.Min(chunkSize, length - offset)));
        }

        Spans = spans;
    }

    /// <summary>Gets the number of bytes in the region.</summary>
    public long Length { get; }

    /// <summary>Gets the largest number of bytes in one chunk.</summary>
    public int ChunkSize { get; }

    /// <summary>Gets the number of bytes consecutive chunks share.</summary>
    public int Overlap { get; }

    /// <summary>Gets the distance between the starts of consecutive chunks: <see cref="ChunkSize"/> minus <see cref="Overlap"/>.</summary>
    public int Stride { get; }

    /// <summary>Gets the chunks, in ascending offset order, or an empty list if the region is empty.</summary>
    public IReadOnlyList<ChunkSpan> Spans { get; }

    /// <summary>Creates a plan for a search for a byte sequence, overlapping chunks by one byte less than the sequence.</summary>
    /// <param name="length">The number of bytes in the region.</param>
    /// <param name="chunkSize">The largest number of bytes in one chunk.</param>
    /// <param name="needleLength">The length of the byte sequence to search for.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="length"/> is negative, <paramref name="chunkSize"/> or <paramref name="needleLength"/> is not
    /// positive, or <paramref name="needleLength"/> is greater than <paramref name="chunkSize"/>.
    /// </exception>
    public static ChunkPlan ForNeedle(long length, int chunkSize, int needleLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(needleLength);

        return Create(length, chunkSize, needleLength - 1, "needle");
    }

    /// <summary>Creates a plan for a search for candidate structures, overlapping chunks by the whole span.</summary>
    /// <param name="length">The number of bytes in the region.</param>
    /// <param name="chunkSize">The largest number of bytes in one chunk.</param>
    /// <param name="span">The number of bytes of each candidate structure to search.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="length"/> or <paramref name="span"/> is negative, <paramref name="chunkSize"/> is not positive, or
    /// <paramref name="span"/> is not less than <paramref name="chunkSize"/>.
    /// </exception>
    public static ChunkPlan ForSpan(long length, int chunkSize, int span)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(span);

        return Create(length, chunkSize, span, "span");
    }

    /// <summary>Creates a plan with a given overlap.</summary>
    /// <param name="length">The number of bytes in the region.</param>
    /// <param name="chunkSize">The largest number of bytes in one chunk.</param>
    /// <param name="overlap">The number of bytes consecutive chunks share.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="length"/> or <paramref name="overlap"/> is negative, <paramref name="chunkSize"/> is not positive,
    /// or <paramref name="overlap"/> is not less than <paramref name="chunkSize"/>.
    /// </exception>
    public static ChunkPlan For(long length, int chunkSize, int overlap) =>
        Create(length, chunkSize, overlap, "overlap");

    /// <summary>Determines whether a chunk owns the byte at an offset, and so reports a match there.</summary>
    /// <param name="offsetInChunk">The offset of the byte from the chunk's start.</param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="offsetInChunk"/> is at least 0 and less than <see cref="Stride"/>;
    /// otherwise, <see langword="false"/>.
    /// </returns>
    public bool Owns(long offsetInChunk) => offsetInChunk >= 0 && offsetInChunk < Stride;

    /// <summary>Throws if the plan's overlap is smaller than a search needs to find a match across a chunk boundary.</summary>
    /// <param name="required">The number of bytes of overlap the search needs, usually the match's width minus one.</param>
    /// <param name="what">The name of what is searched for, used in the exception message.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="required"/> is negative.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="what"/> is <see langword="null"/>, empty, or whitespace, or <see cref="Overlap"/> is less than
    /// <paramref name="required"/>.
    /// </exception>
    public void RequireOverlap(int required, string what)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(required);
        ArgumentException.ThrowIfNullOrWhiteSpace(what);

        if (Overlap < required)
        {
            throw new ArgumentException(
                $"The chunk plan overlaps by {Overlap} byte(s), which is less than the {required} " +
                $"byte(s) a {what} needs to survive a chunk boundary; a match straddling one would be " +
                "reported as absent rather than found.");
        }
    }

    private static ChunkPlan Create(long length, int chunkSize, int overlap, string what)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunkSize);
        ArgumentOutOfRangeException.ThrowIfNegative(overlap);

        if (overlap >= chunkSize)
        {
            // A stride of zero or less would never reach the region's end. Refusing names the two
            // values rather than looping forever.
            throw new ArgumentOutOfRangeException(
                nameof(overlap),
                overlap,
                $"An overlap of {overlap} byte(s) for a {chunkSize}-byte chunk does not advance the scan, " +
                $"so the {what} cannot be covered.");
        }

        return new ChunkPlan(length, chunkSize, overlap);
    }
}
