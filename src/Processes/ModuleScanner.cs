namespace Meadowlark.Foundation.Processes;

/// <summary>
/// Scans a module's image for a byte pattern, so an address can be measured rather than transcribed.
/// </summary>
/// <remarks>
/// <para>
/// Walks readable regions rather than the image span, because <c>ReadProcessMemory</c> is all-or-nothing; neighboring
/// readable regions are merged so a pattern can straddle their seam.
/// </para>
/// <para>
/// An unreadable chunk is skipped and counted, and <see cref="ModuleScanResult.IsConclusive"/> is then false.
/// </para>
/// </remarks>
public sealed class ModuleScanner
{
    /// <summary>How much of a readable span is read per pass.</summary>
    /// <remarks>
    /// One mebibyte: a 32 MB image is thirty-odd reads rather than thousands, and a failed read costs one
    /// transient allocation rather than a copy of the image.
    /// </remarks>
    private const int ChunkSize = 1 << 20;

    /// <summary>How far the region walk steps when the kernel will not describe an address at all.</summary>
    private const int PageSize = 0x1000;

    private readonly IMemoryReader _reader;

    /// <summary>Creates a scanner over the reader's module.</summary>
    /// <param name="reader">Reads the module's image.</param>
    public ModuleScanner(IMemoryReader reader)
    {
        _reader = reader;
    }

    /// <summary>Finds the first match of a pattern in the module's image.</summary>
    public ModuleScanResult Find(BytePattern pattern)
    {
        var spans = ReadableSpans();

        var readable = 0L;
        foreach (var span in spans)
        {
            readable += span.Length;
        }

        var searched = 0L;
        var spansRead = 0;
        var spansUnreadable = 0;

        foreach (var span in spans)
        {
            // The overlap makes a match straddling a chunk boundary findable; spans are merged before the plan is built.
            var plan = ChunkPlan.ForNeedle(span.Length, ChunkSize, pattern.Length);
            var lost = false;
            var reached = 0L;

            foreach (var chunk in plan.Spans)
            {
                var address = span.Address + (nint)chunk.Offset;
                byte[] window;

                try
                {
                    window = _reader.ReadBytes(address, chunk.Count);
                }
                catch (MemoryReadException)
                {
                    // The kernel called this span readable and then the read failed — a protection that
                    // changed under us, or a page the region walk was not told about. Either way the span
                    // is no longer evidence, so it is not credited.
                    lost = true;
                    continue;
                }

                if (window.Length != chunk.Count)
                {
                    lost = true;
                }

                reached = chunk.Offset + window.Length;

                if (pattern.FindFirst(window) is var index && index >= 0)
                {
                    return new ModuleScanResult(
                        Pattern: pattern,
                        Match: address + index,
                        BytesSearched: searched + Math.Min(reached, span.Length),
                        BytesReadable: readable,
                        SpansRead: spansRead,
                        SpansUnreadable: spansUnreadable);
                }
            }

            if (lost)
            {
                spansUnreadable++;
            }
            else
            {
                searched += span.Length;
                spansRead++;
            }
        }

        return new ModuleScanResult(
            Pattern: pattern,
            Match: null,
            BytesSearched: searched,
            BytesReadable: readable,
            SpansRead: spansRead,
            SpansUnreadable: spansUnreadable);
    }

    /// <summary>The module's readable spans, with neighbouring readable regions merged.</summary>
    /// <remarks>
    /// The kernel splits a readable run wherever protection changes, so unmerged regions would hide a needle across the
    /// seam.
    /// </remarks>
    private List<(nint Address, long Length)> ReadableSpans()
    {
        var module = _reader.Module;
        var spans = new List<(nint Address, long Length)>();

        var openAt = nint.Zero;
        var openLength = 0L;

        var address = module.BaseAddress;

        while (address < module.End)
        {
            bool readable;
            nint regionStart;
            long regionSize;

            try
            {
                var region = _reader.Query(address);

                regionStart = region.BaseAddress;
                regionSize = (long)region.Size;
                readable = region.IsReadable;
            }
            catch (MemoryReadException)
            {
                // Nothing is mapped here at all, so a page is all there is to step past.
                regionStart = address;
                regionSize = PageSize;
                readable = false;
            }

            if (regionSize <= 0)
            {
                regionStart = address;
                regionSize = PageSize;
                readable = false;
            }

            var regionEnd = regionStart + (nint)regionSize;

            // Only the part of the region that lies inside the image: a region can start before the image
            // base or run past its end, and either would otherwise be searched as though it were the module.
            var from = regionStart < module.BaseAddress ? module.BaseAddress : regionStart;
            var to = regionEnd > module.End ? (nint)module.End : regionEnd;
            var length = (long)(to - from);

            if (readable && length > 0)
            {
                if (openLength > 0 && openAt + (nint)openLength == from)
                {
                    openLength += length;
                }
                else
                {
                    if (openLength > 0)
                    {
                        spans.Add((openAt, openLength));
                    }

                    openAt = from;
                    openLength = length;
                }
            }

            address = regionEnd > address ? regionEnd : address + PageSize;
        }

        if (openLength > 0)
        {
            spans.Add((openAt, openLength));
        }

        return spans;
    }
}
