namespace Meadowlark.Foundation.Processes;

/// <summary>Provides the searches of <see cref="IMemoryReader"/>, over any reader's regions.</summary>
/// <remarks>
/// A search uses only the reader's <see cref="IMemoryReader.Regions"/>, <see cref="IMemoryReader.ChunksOf"/>,
/// <see cref="IMemoryReader.ChunkSize"/>, <see cref="IMemoryReader.BufferPool"/>, and
/// <see cref="IMemoryReader.Parallelism"/>, which is the largest number of workers it divides the regions between.
/// </remarks>
public static class RegionSearch
{
    /// <summary>Finds the first addresses that hold a byte sequence.</summary>
    /// <param name="reader">The reader whose regions are searched.</param>
    /// <param name="needle">The bytes to search for.</param>
    /// <param name="scope">The kinds of region to search.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping.</param>
    /// <returns>The addresses, in address order, and the counts of the search.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> or <paramref name="maximumBytes"/> is not positive.</exception>
    /// <exception cref="ArgumentException"><paramref name="needle"/> is empty.</exception>
    public static MemorySearchResult FindBytes(
        IMemoryReader reader,
        ReadOnlySpan<byte> needle,
        MemoryScope scope,
        int maximum,
        long maximumBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);

        if (needle.Length == 0)
        {
            throw new ArgumentException("The byte sequence to search for is empty.", nameof(needle));
        }

        // Copied because the worker delegate cannot capture a span.
        var pattern = needle.ToArray();

        var run = Run(reader, scope, maximum, maximumBytes, (region, wanted, remaining) =>
        {
            var found = ChunkedScan.FindSequence(
                ChunkPlan.ForNeedle((long)region.Size, reader.ChunkSize, pattern.Length),
                reader.ChunksOf(region),
                pattern,
                wanted,
                remaining,
                reader.BufferPool);

            return new ScanRunPart<nint>(
                [.. found.Offsets.Select(offset => region.BaseAddress + (nint)offset)],
                found.BytesScanned,
                found.ChunksUnreadable);
        });

        return new MemorySearchResult(
            Hits: run.Hits,
            BytesScanned: run.BytesScanned,
            RegionsScanned: run.Regions,
            ChunksUnreadable: run.ChunksUnreadable,
            StoppedAtBudget: run.StoppedAtBudget);
    }

    /// <summary>Finds the 8-byte-aligned pointers to any of a set of addresses, in one pass.</summary>
    /// <param name="reader">The reader whose regions are searched.</param>
    /// <param name="values">The addresses to search for pointers to.</param>
    /// <param name="scope">The kinds of region to search.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping.</param>
    /// <returns>The pointers, in address order, and the counts of the search.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> or <paramref name="maximumBytes"/> is not positive.</exception>
    /// <exception cref="ArgumentException"><paramref name="values"/> is empty.</exception>
    public static PointerSearchResult FindPointersTo(
        IMemoryReader reader,
        IReadOnlyCollection<nint> values,
        MemoryScope scope,
        int maximum,
        long maximumBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);

        if (values.Count == 0)
        {
            throw new ArgumentException("The set of addresses to search for is empty.", nameof(values));
        }

        var wanted = new HashSet<long>(values.Select(value => (long)value));

        var run = Run(reader, scope, maximum, maximumBytes, (region, quota, remaining) =>
            PointerHits(region, ChunkedScan.FindValues(
                ChunkPlan.ForNeedle((long)region.Size, reader.ChunkSize, sizeof(long)),
                reader.ChunksOf(region),
                wanted,
                quota,
                remaining,
                reader.BufferPool)));

        return new PointerSearchResult(
            Hits: run.Hits,
            BytesScanned: run.BytesScanned,
            RegionsScanned: run.Regions,
            ChunksUnreadable: run.ChunksUnreadable,
            StoppedAtBudget: run.StoppedAtBudget);
    }

    /// <summary>Finds the 8-byte-aligned pointers to any byte of a block, in one pass.</summary>
    /// <param name="reader">The reader whose regions are searched.</param>
    /// <param name="start">The address of the block's first byte.</param>
    /// <param name="length">The number of bytes in the block.</param>
    /// <param name="scope">The kinds of region to search.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping.</param>
    /// <returns>The pointers, in address order, and the counts of the search.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="length"/>, <paramref name="maximum"/>, or <paramref name="maximumBytes"/> is not positive.
    /// </exception>
    public static PointerSearchResult FindPointersInto(
        IMemoryReader reader,
        nint start,
        long length,
        MemoryScope scope,
        int maximum,
        long maximumBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);

        var run = Run(reader, scope, maximum, maximumBytes, (region, quota, remaining) =>
            PointerHits(region, ChunkedScan.FindValuesInRange(
                ChunkPlan.ForNeedle((long)region.Size, reader.ChunkSize, sizeof(long)),
                reader.ChunksOf(region),
                start,
                length,
                quota,
                remaining,
                reader.BufferPool)));

        return new PointerSearchResult(
            Hits: run.Hits,
            BytesScanned: run.BytesScanned,
            RegionsScanned: run.Regions,
            ChunksUnreadable: run.ChunksUnreadable,
            StoppedAtBudget: run.StoppedAtBudget);
    }

    /// <summary>Finds the structures that hold a pointer to <paramref name="parent"/>, and the offset of that pointer.</summary>
    /// <param name="reader">The reader whose regions are searched.</param>
    /// <param name="parent">The address the child structures point to.</param>
    /// <param name="backOffset">The offset of the pointer in each child, or <see langword="null"/> to try every 8-byte-aligned offset.</param>
    /// <param name="span">The number of bytes of each candidate child to search.</param>
    /// <param name="scope">The kinds of region to search.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping.</param>
    /// <returns>The candidate children, in address order, and the counts of the search.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="span"/> is negative or not less than the reader's <see cref="IMemoryReader.ChunkSize"/>, or
    /// <paramref name="maximum"/> or <paramref name="maximumBytes"/> is not positive.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> cannot be an address.</exception>
    public static ChildSearchResult FindChild(
        IMemoryReader reader,
        nint parent,
        int? backOffset,
        int span,
        MemoryScope scope,
        int maximum,
        long maximumBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(span);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);

        if (span >= reader.ChunkSize)
        {
            // The chunk plan checks this too, but inside a worker, where the exception would be wrapped in an
            // AggregateException and thrown only after the region walk.
            throw new ArgumentOutOfRangeException(
                nameof(span),
                span,
                $"A span of {span} byte(s) is not less than the reader's chunk size of {reader.ChunkSize} byte(s). " +
                "Shorten the span or increase the chunk size.");
        }

        if (parent == 0 || AddressValidation.Describe(parent) is not null)
        {
            throw new ArgumentException(
                $"The parent 0x{(long)parent:X} cannot be an address.",
                nameof(parent));
        }

        var offsets = backOffset is { } known
            ? [known]
            : ChildSearch.Offsets(span);

        var run = Run(reader, scope, maximum, maximumBytes, (region, quota, remaining) =>
        {
            var found = ChunkedScan.FindChildren(
                ChunkPlan.ForSpan((long)region.Size, reader.ChunkSize, span),
                reader.ChunksOf(region),
                parent,
                span,
                offsets,
                quota,
                remaining,
                reader.BufferPool);

            return new ScanRunPart<ChildHit>(
                [.. found.Hits.Select(hit => new ChildHit(region.BaseAddress + (nint)hit.Start, hit.BackOffset))],
                found.BytesScanned,
                found.ChunksUnreadable);
        });

        return new ChildSearchResult(
            Hits: run.Hits,
            BytesScanned: run.BytesScanned,
            RegionsScanned: run.Regions,
            ChunksUnreadable: run.ChunksUnreadable,
            StoppedAtBudget: run.StoppedAtBudget);
    }

    /// <summary>Converts one region's pointer hits from region offsets to addresses.</summary>
    private static ScanRunPart<PointerHit> PointerHits(MemoryRegion region, ValueScanResult found) =>
        new(
            [.. found.Hits.Select(hit => new PointerHit(region.BaseAddress + (nint)hit.Offset, (nint)hit.Value))],
            found.BytesScanned,
            found.ChunksUnreadable);

    /// <summary>Walks the regions, divides them between workers, runs each worker's pass, and merges the hits.</summary>
    /// <param name="reader">The reader whose regions are searched.</param>
    /// <param name="scope">The kinds of region to search.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping.</param>
    /// <param name="scanRegion">The method that scans one region for at most the given hits within the given bytes.</param>
    private static (List<THit> Hits, long BytesScanned, int Regions, int ChunksUnreadable, bool StoppedAtBudget) Run<THit>(
        IMemoryReader reader,
        MemoryScope scope,
        int maximum,
        long maximumBytes,
        Func<MemoryRegion, int, long, ScanRunPart<THit>> scanRegion)
        where THit : IComparable<THit>
    {
        var regions = reader.Regions(scope).ToList();
        List<long> lengths = [.. regions.Select(region => (long)region.Size)];
        var shares = ScanSchedule.For(lengths, maximumBytes, reader.Parallelism);

        var (hits, scanned, unreadable) = ScanRun.Across(
            shares,
            index => Worker(regions, lengths, shares[index], maximum, scanRegion),
            maximum);

        return (hits, scanned, regions.Count, unreadable, ScanRun.StoppedAtBudget(lengths, maximumBytes));
    }

    /// <summary>Runs one worker's pass over its share of the regions.</summary>
    private static ScanRunPart<THit> Worker<THit>(
        List<MemoryRegion> regions,
        List<long> regionLengths,
        ScanShare share,
        int maximum,
        Func<MemoryRegion, int, long, ScanRunPart<THit>> scanRegion)
    {
        var hits = new List<THit>();
        var scanned = 0L;
        var unreadable = 0;
        var remaining = share.MaximumBytes;
        var reachable = share.Reachable(regionLengths, found: 0, maximum);

        // The hit limit is a loop condition because ChunkedScan throws for a maximum of 0, which would surface as an
        // AggregateException. ScanMerge trims the merged hits to the same maximum, so stopping here loses nothing.
        for (var index = 0; index < reachable && remaining > 0 && hits.Count < maximum; index++)
        {
            var length = regionLengths[share.FirstRegion + index];

            // The share's budget is in region bytes, but ChunkedScan counts the overlap between chunks as read again. A
            // region the budget covers is therefore read without a limit; otherwise, the overlap would use up the budget
            // before the last chunk, and StoppedAtBudget would not show it.
            var limit = length <= remaining ? long.MaxValue : remaining;
            var found = scanRegion(regions[share.FirstRegion + index], maximum - hits.Count, limit);

            hits.AddRange(found.Hits);
            scanned += found.BytesScanned;
            unreadable += found.ChunksUnreadable;
            remaining -= length;
        }

        return new ScanRunPart<THit>(hits, scanned, unreadable);
    }
}
