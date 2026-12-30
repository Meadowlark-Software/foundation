using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Meadowlark.Foundation.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Represents the rate limits for each signed-in person, or each address when no one is signed in, bound from the
/// <c>RateLimits</c> configuration section.
/// </summary>
/// <remarks>
/// A limit below 1, or a negative <see cref="RequestsWaiting"/>, stops the app from starting. An address is the one the
/// listed proxies give, and an IPv6 address counts by its first 64 bits. Each process counts separately, so three
/// processes allow up to three times each limit; set a hard limit at the gateway.
/// </remarks>
public sealed record RateLimitSettings : ICheckedSettings
{
    internal const string SectionName = "RateLimits";

    /// <summary>Gets the number of requests per minute to any endpoint, for each person or address. The default is 300.</summary>
    public int PermitsPerMinute { get; init; } = 300;

    /// <summary>
    /// Gets the number of requests per minute to endpoints that require <see cref="RateLimits.SignIn"/>, for each address.
    /// The default is 10.
    /// </summary>
    public int SignInPermitsPerMinute { get; init; } = 10;

    /// <summary>
    /// Gets the number of requests per minute to endpoints that require <see cref="RateLimits.Costly"/>, for each person or
    /// address. The default is 30.
    /// </summary>
    public int CostlyPermitsPerMinute { get; init; } = 30;

    /// <summary>
    /// Gets the number of requests per minute for the client's files, for each address, since files are served before
    /// sign-in is read. The default is 300.
    /// </summary>
    public int FilePermitsPerMinute { get; init; } = 300;

    /// <summary>Gets the number of concurrent requests for each person or address. The default is 8.</summary>
    public int RequestsAtOnce { get; init; } = 8;

    /// <summary>
    /// Gets the number of requests for each person or address that wait, oldest first, for a concurrency slot before the
    /// rest are answered 429. The default is 32; 0 means none wait.
    /// </summary>
    public int RequestsWaiting { get; init; } = 32;

    void ICheckedSettings.Check(SettingsCheck check) => check
        .Require(PermitsPerMinute >= 1, nameof(PermitsPerMinute), $"at least 1; it is {PermitsPerMinute}")
        .Require(SignInPermitsPerMinute >= 1, nameof(SignInPermitsPerMinute), $"at least 1; it is {SignInPermitsPerMinute}")
        .Require(CostlyPermitsPerMinute >= 1, nameof(CostlyPermitsPerMinute), $"at least 1; it is {CostlyPermitsPerMinute}")
        .Require(FilePermitsPerMinute >= 1, nameof(FilePermitsPerMinute), $"at least 1; it is {FilePermitsPerMinute}")
        .Require(RequestsAtOnce >= 1, nameof(RequestsAtOnce), $"at least 1; it is {RequestsAtOnce}")
        .Require(RequestsWaiting >= 0, nameof(RequestsWaiting), $"at least 0; it is {RequestsWaiting}");

    internal void ApplyTo(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = (context, _) => TooManyRequests.AnswerAsync(context.HttpContext, context.Lease);
        options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
            PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(Requester(context), _ => PerMinute(PermitsPerMinute))),
            PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetConcurrencyLimiter(Requester(context), _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = RequestsAtOnce,
                    QueueLimit = RequestsWaiting,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                })));
        options.AddPolicy(RateLimits.SignIn, context =>
            RateLimitPartition.GetFixedWindowLimiter(Address(context), _ => PerMinute(SignInPermitsPerMinute)));
        options.AddPolicy(RateLimits.Costly, context =>
            RateLimitPartition.GetFixedWindowLimiter(Requester(context), _ => PerMinute(CostlyPermitsPerMinute)));
    }

    /// <summary>Creates the limiter for the client's files, counted by address, since files are served before sign-in is read.</summary>
    internal PartitionedRateLimiter<HttpContext> FileLimiter() =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
            RateLimitPartition.GetFixedWindowLimiter(Address(context), _ => PerMinute(FilePermitsPerMinute)));

    /// <summary>Creates the limiter for sign-in requests that no endpoint answers, counted by address.</summary>
    internal PartitionedRateLimiter<HttpContext> SignInLimiter() =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
            RateLimitPartition.GetFixedWindowLimiter(Address(context), _ => PerMinute(SignInPermitsPerMinute)));

    /// <summary>Gets the partition key: the signed-in person, otherwise the client address the listed proxies give.</summary>
    private static string Requester(HttpContext context)
    {
        var person = context.User.PersonKey();
        return context.User.Identity?.IsAuthenticated == true && person is not null ? $"person:{person}" : Address(context);
    }

    private static string Address(HttpContext context) => $"address:{AddressKey(context.Connection.RemoteIpAddress)}";

    /// <summary>Gets the partition key for an address.</summary>
    /// <remarks>
    /// An IPv6 address counts by its first 64 bits, since a home or server is assigned that many and could otherwise use a
    /// fresh address, and a fresh limit, for every request. An IPv4-mapped IPv6 address counts as the IPv4 address.
    /// </remarks>
    internal static string AddressKey(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4().ToString();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        bytes.AsSpan(8).Clear();
        return $"{new IPAddress(bytes)}/64";
    }

    private static FixedWindowRateLimiterOptions PerMinute(int permits) => new()
    {
        PermitLimit = permits,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
    };
}
