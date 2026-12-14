namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>What a reader reuses between <see cref="IReadPasses.BeginPass"/> and the pass's end: regions and pages.</summary>
/// <remarks>
/// A small read inside a region already found readable fetches its whole page once, and later reads in that page are
/// copied from it. A page is the unit because a region is page-granular, so a page that holds one readable byte is
/// readable throughout. Shared by the reader's workers, so every touch of the pages is under one lock.
/// </remarks>
internal sealed class ReadPass
{
    /// <summary>The page size on every Windows target this reads: the region granularity.</summary>
    internal const int PageSize = 4096;

    private readonly Lock _lock = new();
    private readonly Dictionary<ulong, byte[]> _pages = [];
    private readonly Stack<byte[]> _spare = new();

    private ReadableRanges? _ranges;
    private int _generation;
    private int _scopes;

    private readonly ProcessMemoryCalls _calls;

    public ReadPass(ProcessMemoryCalls calls)
    {
        _calls = calls;
    }

    /// <summary>Starts a pass, or joins the one under way, which ends when every scope is disposed.</summary>
    public IDisposable Begin()
    {
        lock (_lock)
        {
            if (_scopes++ == 0)
            {
                _ranges = ReadableRanges.None;
                _generation++;
            }
        }

        return new Scope(this);
    }

    /// <summary>Leaves the pass, and after the last scope ends it: nothing is reused until the next one begins.</summary>
    private void End()
    {
        lock (_lock)
        {
            if (--_scopes == 0)
            {
                Forget();
                _ranges = null;
                _generation++;
            }
        }
    }

    /// <summary>Whether <c>[start, end)</c> lies in one region found readable in this pass.</summary>
    public bool Covers(ulong start, ulong end) => Volatile.Read(ref _ranges)?.Covers(start, end) == true;

    /// <summary>Remembers a readable region for the rest of the pass; outside a pass, nothing.</summary>
    public void Remember(MemoryRegion region)
    {
        if (region.Size == 0)
        {
            return;
        }

        var start = (ulong)region.BaseAddress;

        lock (_lock)
        {
            _ranges = _ranges?.With(start, start + region.Size);
        }
    }

    /// <summary>Copies a read that lies in one page of a readable region from that page, fetching it once a pass.</summary>
    /// <returns>Whether <paramref name="destination"/> was filled; when not, the caller reads directly.</returns>
    public bool TryRead(nint address, Span<byte> destination)
    {
        var start = (ulong)address;
        var page = start & ~(ulong)(PageSize - 1);

        if (start + (ulong)destination.Length > page + PageSize || !Covers(page, page + PageSize))
        {
            return false;
        }

        int generation;

        lock (_lock)
        {
            if (_pages.TryGetValue(page, out var cached))
            {
                cached.AsSpan((int)(start - page), destination.Length).CopyTo(destination);

                return true;
            }

            generation = _generation;
        }

        var fetched = Rent();

        if (!_calls.TryRead((nint)(long)page, fetched, out var read, out _) || read != PageSize)
        {
            Return(fetched);

            return false;
        }

        lock (_lock)
        {
            // A pass that ended or restarted during the fetch does not keep a page read before it began.
            if (generation != _generation || !_pages.TryAdd(page, fetched))
            {
                _spare.Push(fetched);
            }

            fetched.AsSpan((int)(start - page), destination.Length).CopyTo(destination);
        }

        return true;
    }

    private void Forget()
    {
        foreach (var page in _pages.Values)
        {
            _spare.Push(page);
        }

        _pages.Clear();
    }

    private byte[] Rent()
    {
        lock (_lock)
        {
            return _spare.TryPop(out var page) ? page : new byte[PageSize];
        }
    }

    private void Return(byte[] page)
    {
        lock (_lock)
        {
            _spare.Push(page);
        }
    }

    /// <summary>One caller's part in the pass, which it leaves once however often it is disposed.</summary>
    private sealed class Scope : IDisposable
    {
        private ReadPass? _pass;

        public Scope(ReadPass pass)
        {
            _pass = pass;
        }

        public void Dispose() => Interlocked.Exchange(ref _pass, null)?.End();
    }
}
