using System.Net;
using System.Net.Http.Headers;
using Meadowlark.Foundation.Http.DependencyInjection;
using Meadowlark.Foundation.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Http.Tests;

public sealed class SourceClientTests : IDisposable
{
    private const string Prices = "https://api.example.test/v1/" + PriceSource.Path;
    private const string Body = "[]";
    private const int AttemptsByDefault = 3;

    private static readonly TimeSpan ShortWait = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan LongWait = TimeSpan.FromMinutes(10);

    // The tests advance the clock during a request, so only the test of the attempt's timeout uses a short timeout.
    private static readonly SourceClientOptions Options = new()
    {
        Product = "Orders",
        Contact = "orders@example.test",
        BaseAddress = new Uri("https://api.example.test/v1/"),
        AttemptTimeout = TimeSpan.FromDays(1),
        Timeout = TimeSpan.FromDays(1),
    };

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero));
    private readonly RecordedResponses _network = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _network.Dispose();

    [Fact]
    public async Task EveryRequestNamesTheApplicationItsVersionAndAContact()
    {
        _network.Answer(Prices, Body);

        await SendAsync(Options);

        Assert.Matches(@"^Orders/\d+\.\d+\.\d+ \(orders@example\.test\)$", Assert.Single(_network.Requests).Headers.UserAgent.ToString());
    }

    [Theory]
    [InlineData("Orders App", "orders@example.test")]
    [InlineData("", "orders@example.test")]
    [InlineData("Orders", " ")]
    [InlineData("Orders", "orders@example.test) Browser/1.0 (")]
    [InlineData("Orders", "orders@example.test\r\nCookie: a=b")]
    [InlineData("Orders", "Zoë")]
    public void ANameOrContactThatMakesNoUserAgentFailsTheRegistration(string product, string contact) =>
        Assert.ThrowsAny<ArgumentException>(() => new ServiceCollection().AddSourceClient<PriceSource>(Options with { Product = product, Contact = contact }));

    [Fact]
    public void ALimitShorterThanWhatItLimitsFailsTheRegistration()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentOutOfRangeException>(() => services.AddSourceClient<PriceSource>(Options with { Timeout = TimeSpan.FromSeconds(1) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => services.AddSourceClient<PriceSource>(Options with { LongestRetryDelay = TimeSpan.FromSeconds(1) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => services.AddSourceClient<PriceSource>(Options with { Retries = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => services.AddSourceClient<PriceSource>(Options with { MaxResponseBytes = 0 }));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task AFailureOfTheSourcesIsRetriedAFewTimesAndThenReturned(HttpStatusCode failure)
    {
        _network.Answer(Prices, failure);

        using var response = await SendAsync(Options);

        Assert.Equal(failure, response.StatusCode);
        Assert.Equal(AttemptsByDefault, _network.Requests.Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task ARefusalIsNeverRetried(HttpStatusCode refusal)
    {
        _network.Answer(Prices, refusal);

        using var response = await SendAsync(Options);

        Assert.Equal(refusal, response.StatusCode);
        Assert.Single(_network.Requests);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task ARequestThatChangesSomethingIsNeverRetried(string method)
    {
        _network.Answer(Prices, HttpStatusCode.ServiceUnavailable);

        using var response = await SendAsync(Options, new HttpMethod(method));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Single(_network.Requests);
    }

    [Fact]
    public async Task AFailureToConnectIsRetried()
    {
        _network.Answer(Prices, _ => throw new HttpRequestException("The source cannot be reached.")).Answer(Prices, Body);

        using var response = await SendAsync(Options);

        Assert.Equal(Body, await response.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task NoRetriesSendsEachRequestOnce()
    {
        _network.Answer(Prices, HttpStatusCode.ServiceUnavailable);

        using var response = await SendAsync(Options with { Retries = 0 });

        Assert.Single(_network.Requests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ARetryWaitsAsLongAsTheSourceAsks(bool asDate)
    {
        var failedAt = _time.GetUtcNow();
        var retriedAt = failedAt;
        _network
            .Answer(Prices, _ => AskingToWait(ShortWait, asDate))
            .Answer(Prices, _ =>
            {
                retriedAt = _time.GetUtcNow();
                return new HttpResponseMessage(HttpStatusCode.OK);
            });

        using var response = await SendAsync(Options with { RetryDelay = TimeSpan.FromMilliseconds(1) });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(retriedAt - failedAt >= ShortWait, $"The retry came {retriedAt - failedAt} after the failure.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ASourceThatAsksForALongWaitIsNotRetried(bool asDate)
    {
        _network.Answer(Prices, _ => AskingToWait(LongWait, asDate));

        using var response = await SendAsync(Options);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Single(_network.Requests);
    }

    [Fact]
    public async Task ASourceThatNeverAnswersIsRetriedAndThenFailsAsARequest()
    {
        using var silent = new SilentSource();

        var impatient = Options with { AttemptTimeout = TimeSpan.FromSeconds(30) };
        var failure = await Assert.ThrowsAsync<HttpRequestException>(() => SendAsync(impatient, network: silent));

        Assert.Equal("api.example.test did not start answering within 30 seconds.", failure.Message);
        Assert.Equal(AttemptsByDefault, silent.Attempts);
    }

    [Fact]
    public async Task ACallerThatCancelsStopsTheRequestAndIsNotTakenForATimeout()
    {
        using var silent = new SilentSource();
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(Token);
        await using var services = Services(Options, silent);

        var request = services.GetRequiredService<IPriceSource>().SendAsync(HttpMethod.Get, caller.Token);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        Assert.Equal(1, silent.Attempts);
    }

    // HttpClient reports its own timeout as a cancellation, which a caller takes for its own.
    [Theory]
    [InlineData("buffered")]
    [InlineData("as text")]
    [InlineData("streamed")]
    public async Task ABodyThatStallsFailsAsARequestHoweverItIsRead(string way)
    {
        await using var services = StalledSource(Options with { AttemptTimeout = TimeSpan.FromSeconds(30), Timeout = TimeSpan.FromMinutes(2) });

        var failure = await Assert.ThrowsAsync<HttpRequestException>(() => AdvanceUntilDoneAsync(ReadAsync(services, way, Token)));

        Assert.Equal("api.example.test did not finish answering within 120 seconds.", failure.Message);
        Assert.Single(_network.Requests);
    }

    [Theory]
    [InlineData("buffered")]
    [InlineData("as text")]
    [InlineData("streamed")]
    public async Task ACallerThatCancelsWhileABodyIsReadIsNotTakenForATimeout(string way)
    {
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(Token);
        await using var services = StalledSource(Options);

        var reading = ReadAsync(services, way, caller.Token);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reading);
    }

    [Fact]
    public async Task RetriesThatTakeTooLongTogetherFailAsARequest()
    {
        using var silent = new SilentSource();

        var impatient = Options with { AttemptTimeout = TimeSpan.FromSeconds(30), Timeout = TimeSpan.FromSeconds(50) };
        var failure = await Assert.ThrowsAsync<HttpRequestException>(() => SendAsync(impatient, network: silent));

        Assert.Equal("api.example.test did not finish answering within 50 seconds.", failure.Message);
        Assert.Equal(2, silent.Attempts);
    }

    [Fact]
    public async Task AHandlerAddedToTheClientRunsForEachAttempt()
    {
        _network.Answer(Prices, HttpStatusCode.ServiceUnavailable);
        using var counting = new CountingHandler();

        using var response = await SendAsync(Options, added: counting);

        Assert.Equal(AttemptsByDefault, counting.Requests);
    }

    // A redirect, or a link read from a source, could reach any service on the application's own network.
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("localhost")]
    public async Task ASourceOnAPrivateAddressIsReachedOnlyIfTheClientAllowsIt(string host)
    {
        using var local = new LocalSource(Body);
        var options = Options with { BaseAddress = new Uri($"http://{host}:{local.Port}/"), Retries = 0 };

        var refused = await Assert.ThrowsAsync<HttpRequestException>(() => RealNetworkAsync(options));
        Assert.StartsWith($"{host} has no public address", refused.Message, StringComparison.Ordinal);
        Assert.False(local.WasReached);

        Assert.Equal(Body, await RealNetworkAsync(options with { AllowsPrivateAddresses = true }));
    }

    // A streamed body had no limit at all, and a buffered one could take 2 GB of memory.
    [Fact]
    public async Task ABodyOverTheLimitFailsWithoutARetryWhetherItIsBufferedOrStreamed()
    {
        _network.Answer(Prices, Body + " ").Answer(Prices, Body + " ");
        var limited = Options with { MaxResponseBytes = Body.Length };
        await using var services = Services(limited, _network);

        var buffered = await Assert.ThrowsAsync<HttpRequestException>(() => SendAsync(limited));
        await using var stream = await services.GetRequiredService<IPriceSource>().OpenAsync(Token);
        using var reader = new StreamReader(stream);
        var streamed = await Assert.ThrowsAsync<HttpRequestException>(() => reader.ReadToEndAsync(Token));

        Assert.Equal("api.example.test sent more than 2 bytes, which is the limit that MaxResponseBytes sets.", buffered.Message);
        Assert.Equal(buffered.Message, streamed.Message);
        Assert.Equal(2, _network.Requests.Count);
    }

    [Fact]
    public async Task ABodyAtTheLimitIsReadWholeAndKeepsItsHeaders()
    {
        _network.Answer(Prices, Body).Answer(Prices, Body);
        var limited = Options with { MaxResponseBytes = Body.Length };
        await using var services = Services(limited, _network);

        using var response = await SendAsync(limited);
        await using var stream = await services.GetRequiredService<IPriceSource>().OpenAsync(Token);
        using var reader = new StreamReader(stream);

        Assert.Equal(Body, await response.Content.ReadAsStringAsync(Token));
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Body, await reader.ReadToEndAsync(Token));
    }

    [Fact]
    public async Task AHandlerAddedToTheClientCannotReadPastTheLimitEitherAndIsNotRetried()
    {
        _network.Answer(Prices, Body + " ");
        using var storing = new StoringHandler();

        await Assert.ThrowsAsync<HttpRequestException>(() => SendAsync(Options with { MaxResponseBytes = Body.Length }, added: storing));

        Assert.Null(storing.Stored);
        Assert.Single(_network.Requests);
    }

    [Fact]
    public async Task AClientCanBeRegisteredWithoutAnInterface()
    {
        _network.Answer(Prices, Body);
        var collection = new ServiceCollection();
        collection.AddSourceClient<PriceSource>(Options).ConfigurePrimaryHttpMessageHandler(() => _network);
        await using var services = collection.BuildServiceProvider();

        using var response = await services.GetRequiredService<PriceSource>().SendAsync(HttpMethod.Get, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<string> RealNetworkAsync(SourceClientOptions options)
    {
        var collection = new ServiceCollection();
        collection.AddSourceClient<PriceSource>(options);
        await using var services = collection.BuildServiceProvider();
        using var response = await services.GetRequiredService<PriceSource>().SendAsync(HttpMethod.Get, Token);
        return await response.Content.ReadAsStringAsync(Token);
    }

    private static async Task<string> ReadAsync(ServiceProvider services, string way, CancellationToken cancellationToken)
    {
        var source = services.GetRequiredService<IPriceSource>();
        switch (way)
        {
            case "buffered":
                using (var response = await source.SendAsync(HttpMethod.Get, cancellationToken))
                {
                    return await response.Content.ReadAsStringAsync(cancellationToken);
                }

            case "as text":
                return await source.ReadAsync(cancellationToken);
            default:
                await using (var stream = await source.OpenAsync(cancellationToken))
                {
                    using var reader = new StreamReader(stream);
                    return await reader.ReadToEndAsync(cancellationToken);
                }
        }
    }

    private ServiceProvider StalledSource(SourceClientOptions options)
    {
        _network.Answer(Prices, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StalledBody()) });
        return Services(options, _network);
    }

    private HttpResponseMessage AskingToWait(TimeSpan wait, bool asDate)
    {
        var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        response.Headers.RetryAfter = asDate ? new RetryConditionHeaderValue(_time.GetUtcNow() + wait) : new RetryConditionHeaderValue(wait);
        return response;
    }

    private ServiceProvider Services(SourceClientOptions options, HttpMessageHandler network, DelegatingHandler? added = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(_time);
        var client = services.AddSourceClient<IPriceSource, PriceSource>(options).ConfigurePrimaryHttpMessageHandler(() => network);
        if (added is not null)
        {
            client.AddHttpMessageHandler(() => added);
        }

        return services.BuildServiceProvider();
    }

    private async Task<HttpResponseMessage> SendAsync(
        SourceClientOptions options, HttpMethod? method = null, HttpMessageHandler? network = null, DelegatingHandler? added = null)
    {
        await using var services = Services(options, network ?? _network, added);
        return await AdvanceUntilDoneAsync(services.GetRequiredService<IPriceSource>().SendAsync(method ?? HttpMethod.Get, Token));
    }

    // Advances the clock until the request ends, however many times it waits. The real limit ends a request that never does.
    private async Task<T> AdvanceUntilDoneAsync<T>(Task<T> request)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!request.IsCompleted && TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(20))
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(TimeSpan.FromMilliseconds(1), TimeProvider.System, Token);
        }

        return request.IsCompleted ? await request : throw new TimeoutException("The request did not end, however far the clock was advanced.");
    }
}
