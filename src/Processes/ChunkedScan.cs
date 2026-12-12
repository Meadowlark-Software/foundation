using System.Buffers;
using System.Buffers.Binary;

namespace Meadowlark.Foundation.Processes;

/// <summary>
/// The portable half of the reader's searches: reading a region in planned chunks and finding what
/// is in them.
/// </summary>
/// <remarks>
/// <para>
/// Only the chunk that owns a match reports it, tested on the position the caller counts (the match, or the child's
/// start), so overlapping chunks never report a hit twice.
/// </para>
/// <para>
/// One buffer is rented per call. The pool is a parameter because <see cref="ArrayPool{T}.Shared"/> is sized for small
/// buffers, not mebibyte chunks.
/// </para>
/// </remarks>
public static class ChunkedScan
{
    /// <summary>How one read chunk is visited: <c>true</c> to keep scanning, <c>false</c> to stop early.</summary>
    /// <param name="offset">Where the chunk starts, region-relative.</param>
    /// <param name="window">The bytes just read, exactly <c>count</c> long.</param>
    public delegate bool ChunkVisitor(long offset, ReadOnlySpan<byte> window);

    /// <summary>What one walk accounted for, which is the half every scan's result shares.</summary>
    /// <param name="Scanned">How many bytes were read.</param>
    /// <param name="ChunksRead">How many spans were read successfully.</param>
    /// <param name="ChunksUnreadable">How many could not be read.</param>
    public readonly record struct ChunkWalk(long Scanned, int ChunksRead, int ChunksUnreadable);

    /// <summary>The one chunk loop: rent, read each planned span, account the bytes, and visit what was read.</summary>
    /// <param name="plan">How the region is chunked.</param>
    /// <param name="read">Reads one chunk.</param>
    /// <param name="maximumBytes">How many bytes to read before stopping, for a bounded scan.</param>
    /// <param name="pool">Where the chunk buffer is rented, or <c>null</c> for the shared pool.</param>
    /// <param name="visit">What to do with each window; <c>false</c> stops the walk.</param>
    /// <returns>What the walk accounted for.</returns>
    /// <remarks>A visitor answers <c>false</c> when its own bound is reached.</remarks>
    public static ChunkWalk Walk(
        ChunkPlan plan,
        ChunkReader read,
        long maximumBytes,
        ArrayPool<byte>? pool,
        ChunkVisitor visit)
    {
        var buffers = pool ?? ArrayPool<byte>.Shared;
        var scanned = 0L;
        var chunksRead = 0;
        var chunksUnreadable = 0;

        var rented = buffers.Rent(plan.ChunkSize);

        try
        {
            foreach (var span in plan.Spans)
            {
                if (scanned >= maximumBytes)
                {
                    break;
                }

                var window = rented.AsSpan(0, span.Count);

                if (!read(span.Offset, window))
                {
                    chunksUnreadable++;
                    continue;
                }

                chunksRead++;
                scanned += span.Count;

                if (!visit(span.Offset, window))
                {
                    break;
                }
            }
        }
        finally
        {
            buffers.Return(rented);
        }

        return new ChunkWalk(scanned, chunksRead, chunksUnreadable);
    }

    /// <summary>Finds every occurrence of a byte sequence, each reported once.</summary>
    /// <param name="plan">How the region is chunked. Its overlap must be at least <c>needle.Length - 1</c>.</param>
    /// <param name="read">Reads one chunk.</param>
    /// <param name="needle">The bytes to look for.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to scan before stopping, for a bounded search.</param>
    /// <param name="pool">Where the chunk buffer is rented, or <c>null</c> for the shared pool.</param>
    /// <exception cref="ArgumentException">
    /// The needle is empty, or the plan's overlap is too small to see it across a boundary.
    /// </exception>
    public static ChunkScanResult FindSequence(
        ChunkPlan plan,
        ChunkReader read,
        ReadOnlySpan<byte> needle,
        int maximum,
        long maximumBytes = long.MaxValue,
        ArrayPool<byte>? pool = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);

        if (needle.Length == 0)
        {
            throw new ArgumentException("A search for nothing would match everything.", nameof(needle));
        }

        plan.RequireOverlap(needle.Length - 1, "needle");

        // A span cannot be captured by the visitor, and the needle is a few bytes; the copy is once per scan while
        // the scan itself reads gigabytes.
        var pattern = needle.ToArray();
        var stride = plan.Stride;
        var hits = new List<long>();

        var walk = Walk(plan, read, maximumBytes, pool, (offset, window) =>
        {
            var from = 0;

            // IndexOf is the vectorised span search.
            while (from + pattern.Length <= window.Length)
            {
                var index = window[from..].IndexOf(pattern);

                if (index < 0)
                {
                    break;
                }

                var at = from + index;

                if (at >= stride)
                {
                    // Later matches are further into the overlap, so they belong to the next chunk
                    // too; stopping here is what keeps one match from being reported twice.
                    break;
                }

                hits.Add(offset + at);

                if (hits.Count >= maximum)
                {
                    return false;
                }

                from = at + 1;
            }

            return true;
        });

        return new ChunkScanResult(
            Offsets: hits,
            BytesScanned: walk.Scanned,
            ChunksRead: walk.ChunksRead,
            ChunksUnreadable: walk.ChunksUnreadable);
    }

    /// <summary>Finds every aligned pointer whose value is exactly <paramref name="value"/>.</summary>
    /// <param name="plan">How the region is chunked.</param>
    /// <param name="read">Reads one chunk.</param>
    /// <param name="value">The value to look for.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to scan before stopping, for a bounded search.</param>
    /// <param name="pool">Where the chunk buffer is rented, or <c>null</c> for the shared pool.</param>
    public static ValueScanResult FindValue(
        ChunkPlan plan,
        ChunkReader read,
        long value,
        int maximum,
        long maximumBytes = long.MaxValue,
        ArrayPool<byte>? pool = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);

        return FindValuesCore(plan, read, new SingleValue(value), maximum, maximumBytes, pool);
    }

    /// <summary>Finds every aligned pointer whose value is in a set, each reported once.</summary>
    /// <param name="plan">How the region is chunked.</param>
    /// <param name="read">Reads one chunk.</param>
    /// <param name="values">The values to look for.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to scan before stopping, for a bounded search.</param>
    /// <param name="pool">Where the chunk buffer is rented, or <c>null</c> for the shared pool.</param>
    /// <remarks>
    /// Steps eight bytes, since pointers in target-allocated structures are 8-byte aligned. One pass answers every value.
    /// </remarks>
    /// <exception cref="ArgumentException">The set is empty.</exception>
    public static ValueScanResult FindValues(
        ChunkPlan plan,
        ChunkReader read,
        IReadOnlyCollection<long> values,
        int maximum,
        long maximumBytes = long.MaxValue,
        ArrayPool<byte>? pool = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);

        if (values.Count == 0)
        {
            throw new ArgumentException("A search for pointers to nothing would find nothing.", nameof(values));
        }

        if (values.Count == 1)
        {
            return FindValue(plan, read, values.First(), maximum, maximumBytes, pool);
        }

        return FindValuesCore(
            plan,
            read,
            new ValueSet(values as HashSet<long> ?? new HashSet<long>(values)),
            maximum,
            maximumBytes,
            pool);
    }

    /// <summary>Finds every aligned pointer whose value falls inside a range — any pointer into a block.</summary>
    /// <param name="plan">How the region is chunked.</param>
    /// <param name="read">Reads one chunk.</param>
    /// <param name="start">The block's first byte.</param>
    /// <param name="length">How many bytes the block spans; must be positive.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to scan before stopping, for a bounded search.</param>
    /// <param name="pool">Where the chunk buffer is rented, or <c>null</c> for the shared pool.</param>
    /// <remarks>
    /// Finds any pointer <i>into</i> the block in one pass; each hit's value says which byte it aims at.
    /// </remarks>
    public static ValueScanResult FindValuesInRange(
        ChunkPlan plan,
        ChunkReader read,
        long start,
        long length,
        int maximum,
        long maximumBytes = long.MaxValue,
        ArrayPool<byte>? pool = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);

        return FindValuesCore(plan, read, new ValueRange(start, length), maximum, maximumBytes, pool);
    }

    /// <summary>The chunk loop every value scan shares, specialised on the match test.</summary>
    private static ValueScanResult FindValuesCore<TMatcher>(
        ChunkPlan plan,
        ChunkReader read,
        TMatcher matcher,
        int maximum,
        long maximumBytes,
        ArrayPool<byte>? pool)
        where TMatcher : struct, IValueMatcher
    {
        plan.RequireOverlap(sizeof(long) - 1, $"{sizeof(long)}-byte word");

        var stride = plan.Stride;
        var hits = new List<ValueOffset>();

        var walk = Walk(plan, read, maximumBytes, pool, (offset, window) =>
        {
            // One bound for both the ownership rule and the window: a word is looked at only when it is
            // owned and wholly inside the chunk. Expressing it once keeps the branch out of the per-word path.
            var lastOwned = Math.Min(stride - 1, window.Length - sizeof(long));

            for (var at = FirstAlignedOffset(offset, sizeof(long)); at <= lastOwned; at += sizeof(long))
            {
                var value = BinaryPrimitives.ReadInt64LittleEndian(window[at..]);

                if (!matcher.Matches(value))
                {
                    continue;
                }

                hits.Add(new ValueOffset(offset + at, value));

                if (hits.Count >= maximum)
                {
                    return false;
                }
            }

            return true;
        });

        return new ValueScanResult(
            Hits: hits,
            BytesScanned: walk.Scanned,
            ChunksRead: walk.ChunksRead,
            ChunksUnreadable: walk.ChunksUnreadable);
    }

    /// <summary>How one word of the scan is tested.</summary>
    private interface IValueMatcher
    {
        /// <summary>Whether the word is one of the values being looked for.</summary>
        bool Matches(long value);
    }

    /// <summary>The one-value matcher: a direct comparison.</summary>
    private readonly struct SingleValue(long value) : IValueMatcher
    {
        public bool Matches(long other) => other == value;
    }

    /// <summary>The many-value matcher: one hash lookup.</summary>
    private readonly struct ValueSet(HashSet<long> values) : IValueMatcher
    {
        public bool Matches(long other) => values.Contains(other);
    }

    /// <summary>The range matcher: any value inside a block, the half-open interval <c>[start, start+length)</c>.</summary>
    /// <remarks>
    /// Half-open rather than inclusive, because a caller passes a base and a size: an inclusive end written as
    /// <c>start + length</c> would match one byte past the block, which for a heap block that abuts another is a
    /// pointer to a different allocation reported as this one's owner.
    /// </remarks>
    private readonly struct ValueRange(long start, long length) : IValueMatcher
    {
        private readonly long _end = start + length;

        public bool Matches(long value) => value >= start && value < _end;
    }

    /// <summary>
    /// Finds the structures that carry a parent's address in a field, and the offset they carry it
    /// at, each reported once.
    /// </summary>
    /// <param name="plan">How the region is chunked. Its overlap must be at least <paramref name="span"/>.</param>
    /// <param name="read">Reads one chunk.</param>
    /// <param name="parent">The address the candidate children refer back to.</param>
    /// <param name="span">How many bytes of each candidate child are searched.</param>
    /// <param name="backOffsets">The offsets to try, from <see cref="ChildSearch.Offsets"/> or offsets already known.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to scan before stopping, for a bounded search.</param>
    /// <param name="pool">Where the chunk buffer is rented, or <c>null</c> for the shared pool.</param>
    /// <remarks>
    /// A start is reported only when its whole span lies inside this read, as <see cref="ChildSearch.StartsWithin"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">The plan's overlap does not cover the span.</exception>
    public static ChildScanResult FindChildren(
        ChunkPlan plan,
        ChunkReader read,
        long parent,
        int span,
        IReadOnlyList<int> backOffsets,
        int maximum,
        long maximumBytes = long.MaxValue,
        ArrayPool<byte>? pool = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(span);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);

        plan.RequireOverlap(span, "span");

        var stride = plan.Stride;
        var hits = new List<ChildOffset>();

        var walk = Walk(plan, read, maximumBytes, pool, (offset, window) =>
        {
            var lastOwned = Math.Min(stride - 1, window.Length - sizeof(long));

            for (var at = FirstAlignedOffset(offset, sizeof(long)); at <= lastOwned; at += sizeof(long))
            {
                if (BinaryPrimitives.ReadInt64LittleEndian(window[at..]) != parent)
                {
                    continue;
                }

                foreach (var start in ChildSearch.StartsWithin(window.Length, at, span, backOffsets))
                {
                    if (start >= stride)
                    {
                        // The start is in this chunk's overlap tail, so the chunk that owns it is
                        // the next one; reporting it here would double it.
                        continue;
                    }

                    hits.Add(new ChildOffset(offset + start, at - start));

                    if (hits.Count >= maximum)
                    {
                        return false;
                    }
                }
            }

            return true;
        });

        return new ChildScanResult(
            Hits: hits,
            BytesScanned: walk.Scanned,
            ChunksRead: walk.ChunksRead,
            ChunksUnreadable: walk.ChunksUnreadable);
    }


    /// <summary>
    /// The first <paramref name="wordSize"/>-byte-aligned offset inside a chunk, so an unaligned chunk start
    /// still scans the words that are there.
    /// </summary>
    /// <remarks>
    /// A stride that is not a multiple of the word size leaves chunk starts unaligned; stepping from zero would miss every
    /// real word.
    /// </remarks>
    private static int FirstAlignedOffset(long chunkOffset, int wordSize) =>
        (int)((wordSize - (chunkOffset % wordSize)) % wordSize);
}
