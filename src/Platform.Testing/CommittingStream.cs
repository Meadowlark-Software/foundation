namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Represents a writable stream that passes its content to a callback when it is flushed or disposed.</summary>
internal sealed class CommittingStream : MemoryStream
{
    private readonly Action<byte[]> _commit;
    private bool _disposed;

    public CommittingStream(Action<byte[]> commit)
    {
        _commit = commit;
    }

    public override void Flush()
    {
        if (!_disposed)
        {
            _commit(ToArray());
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            Flush();
            _disposed = true;
        }

        base.Dispose(disposing);
    }
}
