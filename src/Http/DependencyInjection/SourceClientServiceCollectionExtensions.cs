using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;
using Polly;

namespace Meadowlark.Foundation.Http.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register typed clients for third-party sources.</summary>
public static class SourceClientServiceCollectionExtensions
{
    private const string RetryPipeline = "source";

    /// <summary>Registers a typed client for a third-party source.</summary>
    /// <typeparam name="TClient">The client type, whose constructor takes an <see cref="HttpClient"/>.</typeparam>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="options">The client's <c>User-Agent</c>, base address, retries, and limits.</param>
    /// <returns>The client's builder, for adding handlers such as a cache or a rate limit.</returns>
    /// <exception cref="ArgumentException">
    /// The product and contact in <paramref name="options"/> do not make a valid <c>User-Agent</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The retries in <paramref name="options"/> are negative, a duration or the response's maximum size is not positive, or
    /// a limit is shorter than the duration it limits.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Every request carries a <c>User-Agent</c> such as <c>Factor/1.4.0 (someone@example.com)</c>, whose version is that of
    /// the assembly that declares <typeparamref name="TClient"/>.
    /// </para>
    /// <para>
    /// A request is retried after a 5xx response, a failure to connect, or an attempt that times out. It is never retried
    /// after a 4xx response, such as 429, or if its method is <c>POST</c>, <c>PUT</c>, <c>PATCH</c>, or <c>DELETE</c>. If no
    /// attempt succeeds, the caller receives the last attempt's response or <see cref="HttpRequestException"/>.
    /// </para>
    /// <para>
    /// A request that takes longer than <see cref="SourceClientOptions.Timeout"/> throws <see cref="HttpRequestException"/>,
    /// so <see cref="OperationCanceledException"/> means that the caller canceled it.
    /// </para>
    /// <para>
    /// A response's body is limited to <see cref="SourceClientOptions.MaxResponseBytes"/>, for handlers added to the
    /// returned builder too. A body over the limit fails without a retry.
    /// </para>
    /// <para>
    /// The client connects only to public addresses, for redirects too, unless
    /// <see cref="SourceClientOptions.AllowsPrivateAddresses"/> is set.
    /// </para>
    /// <para>
    /// A handler added to the returned builder runs for each attempt, within its timeout, so a rate limit counts retries too.
    /// Retry delays and timeouts use the registered <see cref="TimeProvider"/>, or <see cref="TimeProvider.System"/> if there
    /// is none.
    /// </para>
    /// </remarks>
    public static IHttpClientBuilder AddSourceClient<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TClient>(
        this IServiceCollection services, SourceClientOptions options)
        where TClient : class =>
        AsSource(services.AddHttpClient<TClient>(), options, typeof(TClient).Assembly);

    /// <summary>Registers a typed client for a third-party source, as the implementation of an interface.</summary>
    /// <typeparam name="TClient">The interface to register the client as.</typeparam>
    /// <typeparam name="TImplementation">The client type, whose constructor takes an <see cref="HttpClient"/>.</typeparam>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="options">The client's <c>User-Agent</c>, base address, retries, and limits.</param>
    /// <returns>The client's builder, for adding handlers such as a cache or a rate limit.</returns>
    /// <exception cref="ArgumentException">
    /// The product and contact in <paramref name="options"/> do not make a valid <c>User-Agent</c>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The retries in <paramref name="options"/> are negative, a duration or the response's maximum size is not positive, or
    /// a limit is shorter than the duration it limits.
    /// </exception>
    /// <remarks>See <see cref="AddSourceClient{TClient}(IServiceCollection, SourceClientOptions)"/>.</remarks>
    public static IHttpClientBuilder AddSourceClient<TClient, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>(
        this IServiceCollection services, SourceClientOptions options)
        where TClient : class
        where TImplementation : class, TClient =>
        AsSource(services.AddHttpClient<TClient, TImplementation>(), options, typeof(TImplementation).Assembly);

    private static IHttpClientBuilder AsSource(IHttpClientBuilder client, SourceClientOptions options, Assembly assembly)
    {
        Check(options);
        var userAgent = SourceUserAgent.Create(options.Product, options.Contact, assembly);

        client.Services.TryAddSingleton(TimeProvider.System);
        client.ConfigureHttpClient(http =>
        {
            http.BaseAddress = options.BaseAddress;
            http.Timeout = Timeout.InfiniteTimeSpan; // RequestTimeoutHandler sets the limit.
            foreach (var part in userAgent)
            {
                http.DefaultRequestHeaders.UserAgent.Add(part);
            }
        });

        if (!options.AllowsPrivateAddresses)
        {
            client.UseSocketsHttpHandler((handler, _) => handler.ConnectCallback = PublicConnection.OpenAsync);
        }

        // Handlers run in the order they are added, so the first timeout covers every attempt, and the one after the retries each.
        client.AddHttpMessageHandler(services => new RequestTimeoutHandler(options.Timeout, services.GetRequiredService<TimeProvider>()));
        if (options.Retries > 0)
        {
            client.AddResilienceHandler(RetryPipeline, (pipeline, context) =>
            {
                var time = context.ServiceProvider.GetRequiredService<TimeProvider>();
                pipeline.TimeProvider = time;
                pipeline.AddRetry(SourceRetries.Create(options, time));
            });
        }

        // Configured after every other handler, so that it runs closest to the source and a cache cannot store more either.
        client.Services.PostConfigure<HttpClientFactoryOptions>(client.Name, factory => factory.HttpMessageHandlerBuilderActions.Add(
            handlers => handlers.AdditionalHandlers.Add(new LimitedResponseHandler(options.MaxResponseBytes))));

        return client.AddHttpMessageHandler(services => new AttemptTimeoutHandler(options.AttemptTimeout, services.GetRequiredService<TimeProvider>()));
    }

    private static void Check(SourceClientOptions options)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(options.Retries);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.RetryDelay, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.LongestRetryDelay, options.RetryDelay);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.AttemptTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Timeout, options.AttemptTimeout);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxResponseBytes);
    }
}
