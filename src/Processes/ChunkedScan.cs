using System.Buffers;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes;

/// <summary>Provides methods that read a region in planned chunks and search what they read.</summary>
/// <remarks>
/// <para>
/// Only the chunk that owns a match's position (the match, or the child's start) reports it, so overlapping chunks never
/// report a hit twice.
/// </para>
/// <para>
/// Each call rents one buffer of the plan's <see cref="ChunkPlan.ChunkSize"/>.
/// </para>
/// </remarks>
public static class ChunkedScan
{
    /// <summary>Represents a method that visits one chunk that was read.</summary>
    /// <param name="offset">The offset in the region where the chunk starts.</param>
    /// <param name="window">The chunk's bytes.</param>
    /// <returns><see langword="true"/> to continue the walk; <see langword="false"/> to stop it.</returns>
    public delegate bool ChunkVisitor(long offset, ReadOnlySpan<byte> window);

    /// <summary>Represents the counts of one walk over a region's chunks.</summary>
    /// <param name="Scanned">The number of bytes read.</param>
    /// <param name="ChunksRead">The number of chunks read successfully.</param>
    /// <param name="ChunksUnreadable">The number of chunks that could not be read.</param>
    public readonly record struct ChunkWalk(long Scanned, int ChunksRead, int ChunksUnreadable);

    /// <summary>Reads each chunk of a plan in order and passes each readable chunk to a visitor.</summary>
    /// <param name="plan">The division of the region into chunks.</param>
    /// <param name="read">The method that reads one chunk.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping.</param>
    /// <param name="pool">The pool to rent the chunk buffer from, or <see langword="null"/> for <see cref="ArrayPool{T}.Shared"/>.</param>
    /// <param name="visit">The method that visits each chunk read; it returns <see langword="false"/> to stop the walk.</param>
    /// <returns>The counts of the walk.</returns>
    /// <remarks>An unreadable chunk is counted and skipped.</remarks>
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

    /// <summary>Finds each occurrence of a byte sequence in a region, reporting each once.</summary>
    /// <param name="plan">The division of the region into chunks; its overlap must be at least <c>needle.Length - 1</c>.</param>
    /// <param name="read">The method that reads one chunk.</param>
    /// <param name="needle">The bytes to search for.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping. The default is no limit.</param>
    /// <param name="pool">The pool to rent the chunk buffer from, or <see langword="null"/> for <see cref="ArrayPool{T}.Shared"/>.</param>
    /// <returns>The offsets of the matches and the counts of the scan.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is not positive.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="needle"/> is empty, or the plan's overlap is too small to find it across a chunk boundary.
    /// </exception>
    public static ScanResult<long> FindSequence(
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
            throw new ArgumentException("The byte sequence to search for is empty.", nameof(needle));
        }

        plan.RequireOverlap(needle.Length - 1, "needle");

        // Copied because the visitor cannot capture a span.
        var pattern = needle.ToArray();
        var stride = plan.Stride;
        var hits = new List<long>();

        var walk = Walk(plan, read, maximumBytes, pool, (offset, window) =>
        {
            var from = 0;

            // IndexOf is vectorized.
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
                    // The next chunk owns this match and any later one.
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

        return new ScanResult<long>(
            Hits: hits,
            BytesScanned: walk.Scanned,
            ChunksRead: walk.ChunksRead,
            ChunksUnreadable: walk.ChunksUnreadable);
    }

    /// <summary>Finds each 8-byte-aligned 64-bit value in a region that equals a value.</summary>
    /// <param name="plan">The division of the region into chunks; its overlap must be at least 7 bytes.</param>
    /// <param name="read">The method that reads one chunk.</param>
    /// <param name="value">The value to search for.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping. The default is no limit.</param>
    /// <param name="pool">The pool to rent the chunk buffer from, or <see langword="null"/> for <see cref="ArrayPool{T}.Shared"/>.</param>
    /// <returns>The values found and the counts of the scan.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is not positive.</exception>
    /// <exception cref="ArgumentException">The plan's overlap is less than 7 bytes.</exception>
    public static ScanResult<ValueOffset> FindValue(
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

    /// <summary>Finds each 8-byte-aligned 64-bit value in a region that is in a set, in one pass.</summary>
    /// <param name="plan">The division of the region into chunks; its overlap must be at least 7 bytes.</param>
    /// <param name="read">The method that reads one chunk.</param>
    /// <param name="values">The values to search for.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping. The default is no limit.</param>
    /// <param name="pool">The pool to rent the chunk buffer from, or <see langword="null"/> for <see cref="ArrayPool{T}.Shared"/>.</param>
    /// <returns>The values found and the counts of the scan.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is not positive.</exception>
    /// <exception cref="ArgumentException"><paramref name="values"/> is empty, or the plan's overlap is less than 7 bytes.</exception>
    public static ScanResult<ValueOffset> FindValues(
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
            throw new ArgumentException("The set of values to search for is empty.", nameof(values));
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

    /// <summary>Finds each 8-byte-aligned 64-bit value in a region that points into a block, in one pass.</summary>
    /// <param name="plan">The division of the region into chunks; its overlap must be at least 7 bytes.</param>
    /// <param name="read">The method that reads one chunk.</param>
    /// <param name="start">The address of the block's first byte.</param>
    /// <param name="length">The number of bytes in the block.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping. The default is no limit.</param>
    /// <param name="pool">The pool to rent the chunk buffer from, or <see langword="null"/> for <see cref="ArrayPool{T}.Shared"/>.</param>
    /// <returns>The values found and the counts of the scan.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> or <paramref name="length"/> is not positive.</exception>
    /// <exception cref="ArgumentException">The plan's overlap is less than 7 bytes.</exception>
    /// <remarks>Each hit's value is the byte of the block it points to.</remarks>
    public static ScanResult<ValueOffset> FindValuesInRange(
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

    /// <summary>Runs the chunk loop every value scan shares, specialized on the match test.</summary>
    private static ScanResult<ValueOffset> FindValuesCore<TMatcher>(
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
            // The last word is one that this chunk owns and that ends inside the window.
            var first = FirstAlignedOffset(offset, sizeof(long));
            var words = Words(window, first, Math.Min(stride - 1, window.Length - sizeof(long)));
            var index = 0;

            while (matcher.IndexIn(words[index..]) is var skipped && skipped >= 0)
            {
                index += skipped;
                hits.Add(new ValueOffset(offset + first + ((long)index * sizeof(long)), words[index]));

                if (hits.Count >= maximum)
                {
                    return false;
                }

                index++;
            }

            return true;
        });

        return new ScanResult<ValueOffset>(
            Hits: hits,
            BytesScanned: walk.Scanned,
            ChunksRead: walk.ChunksRead,
            ChunksUnreadable: walk.ChunksUnreadable);
    }

    /// <summary>Defines how a value scan finds its values.</summary>
    private interface IValueMatcher
    {
        /// <summary>Gets the index of the first word that is one of the values searched for, or -1 if none is.</summary>
        int IndexIn(ReadOnlySpan<long> words);
    }

    /// <summary>Represents a matcher for one value.</summary>
    private readonly struct SingleValue(long value) : IValueMatcher
    {
        public int IndexIn(ReadOnlySpan<long> words) => words.IndexOf(value);
    }

    /// <summary>Represents a matcher for a set of values.</summary>
    /// <remarks>Most words are outside the interval the values span, and comparing with it is faster than a lookup.</remarks>
    private readonly struct ValueSet(HashSet<long> values) : IValueMatcher
    {
        private readonly long _lowest = values.Min();
        private readonly long _highest = values.Max();

        public int IndexIn(ReadOnlySpan<long> words)
        {
            var index = 0;

            while (words[index..].IndexOfAnyInRange(_lowest, _highest) is var skipped && skipped >= 0)
            {
                index += skipped;

                if (values.Contains(words[index]))
                {
                    return index;
                }

                index++;
            }

            return -1;
        }
    }

    /// <summary>Represents a matcher for any value in the half-open interval <c>[start, start + length)</c>.</summary>
    /// <remarks>An inclusive end would match a pointer to an adjacent heap block.</remarks>
    private readonly struct ValueRange(long start, long length) : IValueMatcher
    {
        private readonly long _last = start + length - 1;

        // An interval that overflows holds no value; IndexOfAnyInRange would search for the values outside it.
        public int IndexIn(ReadOnlySpan<long> words) => _last < start ? -1 : words.IndexOfAnyInRange(start, _last);
    }

    /// <summary>Finds the structures in a region that hold a pointer to a parent, and the offset of that pointer, reporting each once.</summary>
    /// <param name="plan">The division of the region into chunks; its overlap must be at least <paramref name="span"/>.</param>
    /// <param name="read">The method that reads one chunk.</param>
    /// <param name="parent">The address the candidate children point to.</param>
    /// <param name="span">The number of bytes of each candidate child to search.</param>
    /// <param name="backOffsets">The offsets to try, from <see cref="ChildSearch.Offsets"/> or already known.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping. The default is no limit.</param>
    /// <param name="pool">The pool to rent the chunk buffer from, or <see langword="null"/> for <see cref="ArrayPool{T}.Shared"/>.</param>
    /// <returns>The candidate children and the counts of the scan.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="span"/> is negative, or <paramref name="maximum"/> is not positive.</exception>
    /// <exception cref="ArgumentException">The plan's overlap is less than <paramref name="span"/>.</exception>
    /// <remarks>
    /// A start is reported only when its whole span lies inside one chunk, as <see cref="ChildSearch.StartsWithin"/> says.
    /// </remarks>
    public static ScanResult<ChildOffset> FindChildren(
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
            // The whole window is read, because a child this chunk owns can hold its pointer in the overlap.
            var first = FirstAlignedOffset(offset, sizeof(long));
            var words = Words(window, first, window.Length - sizeof(long));
            var index = 0;

            while (words[index..].IndexOf(parent) is var skipped && skipped >= 0)
            {
                index += skipped;
                var at = first + (index * sizeof(long));
                index++;

                foreach (var start in ChildSearch.StartsWithin(window.Length, at, span, backOffsets))
                {
                    if (start >= stride)
                    {
                        // The next chunk owns this start.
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

        return new ScanResult<ChildOffset>(
            Hits: hits,
            BytesScanned: walk.Scanned,
            ChunksRead: walk.ChunksRead,
            ChunksUnreadable: walk.ChunksUnreadable);
    }

    /// <summary>Gets the 64-bit words of a chunk whose offsets are from <paramref name="first"/> to <paramref name="last"/>.</summary>
    /// <remarks>The words are in the byte order of this machine, which is the target's.</remarks>
    private static ReadOnlySpan<long> Words(ReadOnlySpan<byte> window, int first, int last) =>
        last < first ? [] : MemoryMarshal.Cast<byte, long>(window[first..(last + sizeof(long))]);

    /// <summary>Gets the first <paramref name="wordSize"/>-byte-aligned offset in a chunk.</summary>
    /// <remarks>
    /// A stride that is not a multiple of the word size leaves chunk starts unaligned, and stepping from zero would miss
    /// every aligned word.
    /// </remarks>
    private static int FirstAlignedOffset(long chunkOffset, int wordSize) =>
        (int)((wordSize - (chunkOffset % wordSize)) % wordSize);
}
