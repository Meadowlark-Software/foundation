namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>Represents the pages a reader reuses from <see cref="IReadPasses.BeginPass"/> until the pass ends.</summary>
/// <remarks>
/// A small read fetches its whole page once, and later reads in that page are copied from it. A region consists of whole
/// pages, so a page is readable if any byte of it is. This class is thread-safe.
/// </remarks>
internal sealed class ReadPass
{
    /// <summary>The page size, and so the region granularity, on every Windows target this reads.</summary>
    internal const int PageSize = 4096;

    private readonly Lock _lock = new();
    private readonly Dictionary<ulong, byte[]> _pages = [];
    private readonly Stack<byte[]> _spare = new();

    // Read without the lock, so that a read outside a pass does not take it.
    private volatile bool _active;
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
                _active = true;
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
                _active = false;
                _generation++;
            }
        }
    }

    /// <summary>Copies a read in one page from that page, fetching the page once per pass.</summary>
    /// <returns>Whether <paramref name="destination"/> was filled, and if not, whether a direct read could fill it.</returns>
    public Outcome Read(nint address, Span<byte> destination)
    {
        var start = (ulong)address;
        var page = start & ~(ulong)(PageSize - 1);

        if (!_active || start + (ulong)destination.Length > page + PageSize)
        {
            return Outcome.NotTried;
        }

        int generation;

        lock (_lock)
        {
            if (_pages.TryGetValue(page, out var cached))
            {
                cached.AsSpan((int)(start - page), destination.Length).CopyTo(destination);

                return Outcome.Copied;
            }

            generation = _generation;
        }

        var fetched = Rent();

        if (!_calls.TryRead((nint)(long)page, fetched, out var read, out _) || read != PageSize)
        {
            Return(fetched);

            return Outcome.Unreadable;
        }

        lock (_lock)
        {
            // If the pass ended or restarted during the fetch, the page may predate the current pass, so do not keep it.
            if (generation != _generation || !_pages.TryAdd(page, fetched))
            {
                _spare.Push(fetched);
            }

            fetched.AsSpan((int)(start - page), destination.Length).CopyTo(destination);
        }

        return Outcome.Copied;
    }

    /// <summary>Specifies what a pass did with a read.</summary>
    public enum Outcome
    {
        /// <summary>There is no pass, or the read crosses pages, so the caller must read directly.</summary>
        NotTried,

        /// <summary>The destination was filled.</summary>
        Copied,

        /// <summary>The page could not be read, so no part of it can.</summary>
        Unreadable,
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

    /// <summary>Represents one caller's part in a pass. Disposing it more than once has no further effect.</summary>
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
