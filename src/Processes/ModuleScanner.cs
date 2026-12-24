using System.Buffers;

namespace Meadowlark.Foundation.Processes;

/// <summary>Provides a scan of a module's image for a byte pattern.</summary>
/// <remarks>
/// The scan reads the image's readable regions, merging adjacent ones so a match can span them. An unreadable chunk is
/// skipped and counted, and <see cref="ModuleScanResult.IsConclusive"/> is then <see langword="false"/> unless a match
/// was found.
/// </remarks>
public sealed class ModuleScanner
{
    /// <summary>Represents the number of bytes read at a time, 1 MiB.</summary>
    /// <remarks>Large enough that an image takes few reads, and small enough that a failed read loses little.</remarks>
    private const int ChunkSize = 1 << 20;

    /// <summary>Represents how far the region walk steps past an address the operating system cannot describe.</summary>
    private const int PageSize = 0x1000;

    private readonly IMemoryReader _reader;

    /// <summary>Initializes a new instance of the <see cref="ModuleScanner"/> class for the reader's module.</summary>
    /// <param name="reader">The reader whose <see cref="IMemoryReader.Module"/> is scanned.</param>
    public ModuleScanner(IMemoryReader reader)
    {
        _reader = reader;
    }

    /// <summary>Finds the first match of a pattern in the module's image.</summary>
    /// <param name="pattern">The pattern to search for.</param>
    /// <returns>The address of the first match, if any, and how much of the image was searched.</returns>
    public ModuleScanResult Find(BytePattern pattern)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(ChunkSize);

        try
        {
            return Find(pattern, buffer);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Finds the first match, reading each chunk into <paramref name="buffer"/>.</summary>
    private ModuleScanResult Find(BytePattern pattern, byte[] buffer)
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
            var plan = ChunkPlan.ForNeedle(span.Length, ChunkSize, pattern.Length);
            var lost = false;

            foreach (var chunk in plan.Spans)
            {
                var address = span.Address + (nint)chunk.Offset;
                var window = buffer.AsSpan(0, chunk.Count);

                try
                {
                    _reader.Read(address, window);
                }
                catch (MemoryReadException)
                {
                    // A page's protection can change after the region walk. The whole span then counts as unsearched.
                    lost = true;
                    continue;
                }

                if (pattern.FindFirst(window) is var index && index >= 0)
                {
                    return new ModuleScanResult(
                        Pattern: pattern,
                        Match: address + index,
                        BytesSearched: searched + chunk.Offset + chunk.Count,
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

    /// <summary>Gets the module's readable spans, with adjacent readable regions merged.</summary>
    /// <remarks>
    /// The operating system splits a readable run wherever protection changes, so unmerged regions would hide a match
    /// across the boundary.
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
                // No region describes this address, so step past one page.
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

            // A region can start before the image or end after it, so keep only the part inside.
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
