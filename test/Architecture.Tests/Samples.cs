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

    public static IServiceCollection AddSampleServices(IServiceCollection services) =>
        services.AddSingleton<IBehavior, RegisteredBehavior>();
}
