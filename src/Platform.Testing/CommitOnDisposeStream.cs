namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>A writable stream that hands its content to a callback once, when disposed.</summary>
internal sealed class CommitOnDisposeStream : MemoryStream
{
    private readonly Action<byte[]> _commit;
    private bool _committed;

    public CommitOnDisposeStream(Action<byte[]> commit)
    {
        _commit = commit;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_committed)
        {
            _committed = true;
            _commit(ToArray());
        }

        base.Dispose(disposing);
    }
}
