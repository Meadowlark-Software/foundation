namespace Meadowlark.Foundation.Http;

/// <summary>Represents a response's body as a stream, which throws once more than a number of bytes are read, or the request's time has passed.</summary>
internal sealed class LimitedStream : Stream
{
    private readonly Stream _body;
    private readonly string? _host;
    private readonly long _maxBytes;
    private readonly TimeLimit? _time;
    private long _read;

    public LimitedStream(Stream body, string? host, long maxBytes, TimeLimit? time)
    {
        _body = body;
        _host = host;
        _maxBytes = maxBytes;
        _time = time;
    }

    public override bool CanRead => _body.CanRead;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        _time?.ThrowIfPassed();
        return Counted(_body.Read(buffer));
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_time is null)
        {
            return Counted(await _body.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));
        }

        return Counted(await _time.RunAsync(token => _body.ReadAsync(buffer, token), cancellationToken).ConfigureAwait(false));
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override async ValueTask DisposeAsync()
    {
        await _body.DisposeAsync().ConfigureAwait(false);
        await base.DisposeAsync().ConfigureAwait(false);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _body.Dispose();
        }

        base.Dispose(disposing);
    }

    private int Counted(int bytes)
    {
        _read += bytes;

        // Only the host, because the rest of the address may hold a key.
        return _read <= _maxBytes
            ? bytes
            : throw new HttpRequestException(
                HttpRequestError.ConfigurationLimitExceeded,
                $"{_host} sent more than {_maxBytes} bytes, which is the limit that {nameof(SourceClientOptions.MaxResponseBytes)} sets.");
    }
}
