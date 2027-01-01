using System.Net;

namespace Meadowlark.Foundation.Http;

/// <summary>Represents a response's body, which fails to read past a number of bytes, or past the request's time.</summary>
internal sealed class LimitedContent : HttpContent
{
    private readonly HttpContent _content;
    private readonly string? _host;
    private readonly long _maxBytes;
    private readonly TimeLimit? _time;

    public LimitedContent(HttpContent content, string? host, long maxBytes, TimeLimit? time)
    {
        _content = content;
        _host = host;
        _maxBytes = maxBytes;
        _time = time;
        foreach (var (name, values) in content.Headers.NonValidated)
        {
            Headers.TryAddWithoutValidation(name, values);
        }
    }

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
        SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
    {
        var body = await CreateContentReadStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (body.ConfigureAwait(false))
        {
            await body.CopyToAsync(stream, cancellationToken).ConfigureAwait(false);
        }
    }

    protected override Task<Stream> CreateContentReadStreamAsync() => CreateContentReadStreamAsync(CancellationToken.None);

    protected override async Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) =>
        new LimitedStream(await _content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false), _host, _maxBytes, _time);

    protected override Stream CreateContentReadStream(CancellationToken cancellationToken) =>
        new LimitedStream(_content.ReadAsStream(cancellationToken), _host, _maxBytes, _time);

    protected override void SerializeToStream(Stream stream, TransportContext? context, CancellationToken cancellationToken)
    {
        using var body = CreateContentReadStream(cancellationToken);
        body.CopyTo(stream);
    }

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _content.Dispose();
        }

        base.Dispose(disposing);
    }
}
