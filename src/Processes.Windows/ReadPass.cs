namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>Represents the readable regions and pages a reader reuses from <see cref="IReadPasses.BeginPass"/> until the pass ends.</summary>
/// <remarks>
/// A small read in a region already found readable fetches its whole page once, and later reads in that page are copied
/// from it; a region is whole pages, so the whole page is readable. The reader's threads share it, so the pages are
/// accessed under one lock.
/// </remarks>
internal sealed class ReadPass
{
    /// <summary>The page size, and so the region granularity, on every Windows target this reads.</summary>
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

    /// <summary>Starts a pass, or joins the current one; the pass ends when every scope is disposed.</summary>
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

    /// <summary>Leaves the pass, ending it after the last scope; nothing is reused until the next pass begins.</summary>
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

    /// <summary>Determines whether <c>[start, end)</c> is in one region found readable in this pass.</summary>
    public bool Covers(ulong start, ulong end) => Volatile.Read(ref _ranges)?.Covers(start, end) == true;

    /// <summary>Remembers a readable region for the rest of the pass; outside a pass, does nothing.</summary>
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

    /// <summary>Copies a read in one page of a readable region from that page, fetching the page once per pass.</summary>
    /// <returns>Whether <paramref name="destination"/> was filled; if not, the caller reads directly.</returns>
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

    /// <summary>Represents one caller's part in a pass, which it leaves once, however often it is disposed.</summary>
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
