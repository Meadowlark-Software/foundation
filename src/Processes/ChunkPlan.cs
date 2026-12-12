namespace Meadowlark.Foundation.Processes;

/// <summary>
/// How a region of memory is divided into overlapping reads, and which of them owns each byte.
/// </summary>
/// <remarks>
/// <para>
/// Each byte is owned by exactly one chunk, its leading <see cref="Stride"/> bytes, and only the owner reports a match.
/// </para>
/// <para>
/// <see cref="ForSpan"/> overlaps by the whole candidate span, so the chunk owning a child's start also holds its
/// back-pointer.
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

    /// <summary>How many bytes the region holds.</summary>
    public long Length { get; }

    /// <summary>The largest number of bytes one chunk may hold.</summary>
    public int ChunkSize { get; }

    /// <summary>How many bytes consecutive chunks share.</summary>
    public int Overlap { get; }

    /// <summary>How far apart consecutive chunks start: <see cref="ChunkSize"/> less <see cref="Overlap"/>.</summary>
    public int Stride { get; }

    /// <summary>The chunks, in ascending offset order. Empty when the region is empty.</summary>
    public IReadOnlyList<ChunkSpan> Spans { get; }

    /// <summary>
    /// Plans a region for a search for a needle of <paramref name="needleLength"/> bytes.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The length, chunk size or needle length cannot describe a plan.
    /// </exception>
    public static ChunkPlan ForNeedle(long length, int chunkSize, int needleLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(needleLength);

        return Create(length, chunkSize, needleLength - 1, "needle");
    }

    /// <summary>
    /// Plans a region for a search for candidate structures of <paramref name="span"/> bytes.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The length, chunk size or span cannot describe a plan.
    /// </exception>
    public static ChunkPlan ForSpan(long length, int chunkSize, int span)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(span);

        return Create(length, chunkSize, span, "span");
    }

    /// <summary>Plans a region with an overlap stated directly.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The overlap does not advance the scan.</exception>
    public static ChunkPlan For(long length, int chunkSize, int overlap) =>
        Create(length, chunkSize, overlap, "overlap");

    /// <summary>
    /// Whether the chunk owns the byte at <paramref name="offsetInChunk"/>, and is therefore the
    /// one that reports a match there.
    /// </summary>
    public bool Owns(long offsetInChunk) => offsetInChunk >= 0 && offsetInChunk < Stride;

    /// <summary>
    /// Throws when this plan's overlap cannot carry a thing <paramref name="required"/> bytes wide
    /// across a chunk boundary.
    /// </summary>
    /// <param name="required">How many bytes of overlap the search needs: its width minus one.</param>
    /// <param name="what">What is being searched for, named in the message the caller reads.</param>
    /// <exception cref="ArgumentException">The overlap is smaller than <paramref name="required"/>.</exception>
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
