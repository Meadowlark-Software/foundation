namespace Meadowlark.Foundation.Http.Tests;

internal interface IPriceSource
{
    Task<HttpResponseMessage> SendAsync(HttpMethod method, CancellationToken cancellationToken);

    Task<Stream> OpenAsync(CancellationToken cancellationToken);

    Task<string> ReadAsync(CancellationToken cancellationToken);
}

internal sealed class PriceSource : IPriceSource
{
    public const string Path = "prices";

    private readonly HttpClient _http;

    public PriceSource(HttpClient http) => _http = http;

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, CancellationToken cancellationToken) =>
        _http.SendAsync(new HttpRequestMessage(method, Path), cancellationToken);

    public Task<Stream> OpenAsync(CancellationToken cancellationToken) => _http.GetStreamAsync(new Uri(Path, UriKind.Relative), cancellationToken);

    public Task<string> ReadAsync(CancellationToken cancellationToken) => _http.GetStringAsync(new Uri(Path, UriKind.Relative), cancellationToken);
}
