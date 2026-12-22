using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Architecture.Tests;

// Static because it only groups nested sample types.
public static class Samples
{
    public interface IBehavior
    {
        void Act();
    }

    public sealed class RegisteredBehavior : IBehavior
    {
        public void Act()
        {
        }
    }

    public sealed class UnregisteredBehavior : IBehavior
    {
        public void Act()
        {
        }
    }

    public interface ISecondBehavior
    {
        void ActAgain();
    }

    public sealed class TwoPortBehavior : IBehavior, ISecondBehavior
    {
        public void Act()
        {
        }

        public void ActAgain()
        {
        }
    }

    public interface IPriceSource
    {
        Task<decimal> PriceAsync(CancellationToken cancellationToken);
    }

    public sealed class HttpPriceSource : IPriceSource
    {
        private readonly HttpClient _http;

        public HttpPriceSource(HttpClient http) => _http = http;

        public async Task<decimal> PriceAsync(CancellationToken cancellationToken) =>
            decimal.Parse(await _http.GetStringAsync(new Uri("/price", UriKind.Relative), cancellationToken), System.Globalization.CultureInfo.InvariantCulture);
    }

    public sealed class HttpQuoteClient
    {
        private readonly HttpClient _http;

        public HttpQuoteClient(HttpClient http) => _http = http;

        public Task<string> QuoteAsync(CancellationToken cancellationToken) =>
            _http.GetStringAsync(new Uri("/quote", UriKind.Relative), cancellationToken);
    }

    public interface IReader
    {
        string Read();
    }

    public sealed record ReaderSettings(string Path) : IReader
    {
        public string Read() => Path;
    }

    public sealed class FileReader : IReader
    {
        private readonly string _path;

        public FileReader(string path) => _path = path;

        public string Read() => _path;
    }

    public interface IReaderFactory
    {
        IReader ReaderFor(string path);
    }

    public sealed class FileReaderFactory : IReaderFactory
    {
        public IReader ReaderFor(string path) => new FileReader(path);
    }

    public delegate IReader OpenReader(string path);

    public delegate FileReader OpenFileReader(string path);

    public sealed class ReaderSession
    {
        private readonly Func<string, IReader> _open;

        public ReaderSession(bool loud)
        {
            // The switch, the lambda, and the comparison are here for the IL instructions they compile to, some of two
            // bytes.
            _open = path => path.Length switch
            {
                0 => new ReaderSettings("none"),
                1 => new ReaderSettings("one"),
                2 => new ReaderSettings("two"),
                3 => new ReaderSettings("three"),
                _ => loud == path.Length > 9 ? new FileReader(path) : new ReaderSettings(path),
            };
        }

        public string Read(string path) => _open(path).Read();
    }

    public sealed class AsyncReaderSession
    {
        private readonly TimeProvider _time;

        public AsyncReaderSession(TimeProvider time) => _time = time;

        public async Task<string> ReadAsync(string path, CancellationToken cancellationToken)
        {
            await Task.Delay(TimeSpan.Zero, _time, cancellationToken);
            return new FileReader(path).Read();
        }
    }

    public static IServiceCollection AddSampleServices(IServiceCollection services) =>
        services.AddSingleton<IBehavior, RegisteredBehavior>();
}
