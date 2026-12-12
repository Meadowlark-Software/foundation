namespace Meadowlark.Foundation.Processes;

/// <summary>
/// The four searches over a reader's regions: the region walk, the division between workers, and each worker's pass,
/// with the reader supplying only its regions and the kernel read.
/// </summary>
/// <remarks>
/// Platform-specific parts are behind <see cref="IMemoryReader.Regions"/> and <see cref="IMemoryReader.ChunksOf"/>, so the
/// same search runs over a live or scripted process.
/// </remarks>
public static class RegionSearch
{
    /// <summary>The first addresses holding a byte sequence, in address order.</summary>
    /// <param name="reader">The reader whose regions are searched.</param>
    /// <param name="needle">The bytes to look for.</param>
    /// <param name="scope">Which regions to search.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to read before stopping.</param>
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
            throw new ArgumentException("A search for nothing would match everything.", nameof(needle));
        }

        // Copied out of the span so a worker can be a delegate: a `ReadOnlySpan<byte>` is a ref struct and cannot be
        // captured by one.
        var pattern = needle.ToArray();

        var run = Run(reader, scope, maximum, maximumBytes, (region, wanted, remaining) =>
        {
            // The overlap is what keeps a needle at a chunk's very end from being reported absent because it sits in
            // neither chunk whole (ChunkPlan).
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

    /// <summary>The addresses holding a pointer to any of <paramref name="values"/>, in one pass.</summary>
    /// <param name="reader">The reader whose regions are searched.</param>
    /// <param name="values">The addresses to look for.</param>
    /// <param name="scope">Which regions to search.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to read before stopping.</param>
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
            throw new ArgumentException("A search for pointers to nothing would find nothing.", nameof(values));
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

    /// <summary>The addresses holding a pointer <i>into</i> a block, in one pass.</summary>
    /// <param name="reader">The reader whose regions are searched.</param>
    /// <param name="start">The block's first byte.</param>
    /// <param name="length">How many bytes the block spans.</param>
    /// <param name="scope">Which regions to search.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to read before stopping.</param>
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

    /// <summary>The structures that carry <paramref name="parent"/> in a field, and the offset they carry it at.</summary>
    /// <param name="reader">The reader whose regions are searched.</param>
    /// <param name="parent">The address the child structures refer back to.</param>
    /// <param name="backOffset">The offset to look for the parent at, or <c>null</c> to try every offset.</param>
    /// <param name="span">How many bytes of each candidate child to search.</param>
    /// <param name="scope">Which regions to search.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to read before stopping.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The span is negative, or does not fit inside one of the reader's chunks.
    /// </exception>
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
            // Checked here rather than left to the chunk plan inside a worker so the caller gets this failure as
            // itself rather than wrapped in an AggregateException, and before paying for the region walk.
            throw new ArgumentOutOfRangeException(
                nameof(span),
                span,
                $"A candidate structure of {span} byte(s) does not fit inside a {reader.ChunkSize}-byte chunk, so no " +
                "read could hold its back-pointer and its whole span at once. Widen the chunk or shorten the " +
                "span; scanning without the overlap would report absent children that are there.");
        }

        if (parent == 0 || AddressValidation.Describe((long)parent) is not null)
        {
            throw new ArgumentException(
                $"A search for children of 0x{(long)parent:X} cannot find any: that value is not a usable " +
                "address, so nothing in the target can be holding it.",
                nameof(parent));
        }

        // One offset when the caller already knows where the back-pointer sits, every aligned offset otherwise.
        var offsets = backOffset is { } known
            ? [known]
            : ChildSearch.Offsets(span);

        var run = Run(reader, scope, maximum, maximumBytes, (region, quota, remaining) =>
        {
            // The overlap is the span itself, not one byte less: a child whose back-pointer sits just past a chunk
            // boundary can start before it, so the read that owns the start has to hold the pointer too, and
            // ChunkedScan's ownership rule keeps the reads on either side from both reporting it (ChunkPlan).
            var found = ChunkedScan.FindChildren(
                ChunkPlan.ForSpan((long)region.Size, reader.ChunkSize, span),
                reader.ChunksOf(region),
                (long)parent,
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

    /// <summary>One region's pointer-value hits, rebased from region offsets to addresses.</summary>
    private static ScanRunPart<PointerHit> PointerHits(MemoryRegion region, ValueScanResult found) =>
        new(
            [.. found.Hits.Select(hit => new PointerHit(region.BaseAddress + (nint)hit.Offset, (nint)hit.Value))],
            found.BytesScanned,
            found.ChunksUnreadable);

    /// <summary>Walks the regions, divides them between workers, runs each worker's pass and merges the hits.</summary>
    /// <param name="reader">The reader whose regions are searched.</param>
    /// <param name="scope">Which regions to search.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to read before stopping.</param>
    /// <param name="scanRegion">Scans one region for at most the given hits within the given bytes.</param>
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

    /// <summary>One worker's pass over its share of the regions.</summary>
    private static ScanRunPart<THit> Worker<THit>(
        List<MemoryRegion> regions,
        IReadOnlyList<long> regionLengths,
        ScanShare share,
        int maximum,
        Func<MemoryRegion, int, long, ScanRunPart<THit>> scanRegion)
    {
        var hits = new List<THit>();
        var scanned = 0L;
        var unreadable = 0;
        var remaining = share.MaximumBytes;
        var reachable = share.Reachable(regionLengths, found: 0, maximum);

        // The hit quota and the byte budget are loop conditions because ChunkedScan refuses a maximum of zero: an
        // exhausted worker that kept looping would throw out of a parallel body as an AggregateException. ScanMerge
        // trims the merged hits to the same maximum, so stopping here loses nothing.
        for (var index = 0; index < reachable && remaining > 0 && hits.Count < maximum; index++)
        {
            var found = scanRegion(regions[share.FirstRegion + index], maximum - hits.Count, remaining);

            hits.AddRange(found.Hits);
            scanned += found.BytesScanned;
            unreadable += found.ChunksUnreadable;
            remaining -= found.BytesScanned;
        }

        return new ScanRunPart<THit>(hits, scanned, unreadable);
    }
}
