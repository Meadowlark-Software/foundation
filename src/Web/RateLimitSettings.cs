using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// How many requests a person, or an address not signed in, may make a minute: in all, to the endpoints that sign people
/// in, where guessing passwords is what a limit stops, to the endpoints that cost much more than a read, and for the
/// client's files; and how many of one person's requests may be under way at once. Bound from the <c>RateLimits</c>
/// section; a limit below 1, or a negative <see cref="RequestsWaiting"/>, stops the start.
/// </summary>
public sealed record RateLimitSettings
{
    internal const string SectionName = "RateLimits";

    /// <summary>Requests a minute to any endpoint, for each signed-in person or address; 300 unless set.</summary>
    public int PermitsPerMinute { get; init; } = 300;

    /// <summary>Requests a minute to an endpoint that requires <see cref="RateLimits.SignIn"/>, for each address; 10 unless set.</summary>
    public int SignInPermitsPerMinute { get; init; } = 10;

    /// <summary>
    /// Requests a minute to an endpoint that requires <see cref="RateLimits.Costly"/>, for each signed-in person or address;
    /// 30 unless set.
    /// </summary>
    public int CostlyPermitsPerMinute { get; init; } = 30;

    /// <summary>
    /// Requests a minute for the client's files, for each address, as they are served before sign-in is read; 300 unless
    /// set.
    /// </summary>
    public int FilePermitsPerMinute { get; init; } = 300;

    /// <summary>
    /// How many of one person's, or address's, requests are under way at once. A page asks for several things at once; past
    /// this, one client could hold every thread or worker that slow requests wait on, and leave everyone else waiting. 8
    /// unless set.
    /// </summary>
    public int RequestsAtOnce { get; init; } = 8;

    /// <summary>
    /// How many more of one person's requests wait for a place, oldest first, before the rest are answered 429; 32 unless
    /// set, and 0 for none.
    /// </summary>
    public int RequestsWaiting { get; init; } = 32;

    internal void ThrowIfInvalid()
    {
        if (PermitsPerMinute < 1 || SignInPermitsPerMinute < 1 || CostlyPermitsPerMinute < 1 || FilePermitsPerMinute < 1 || RequestsAtOnce < 1)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(PermitsPerMinute)}, {nameof(SignInPermitsPerMinute)}, {nameof(CostlyPermitsPerMinute)}, " +
                $"{nameof(FilePermitsPerMinute)} and {nameof(RequestsAtOnce)} must be at least 1; they are {PermitsPerMinute}, " +
                $"{SignInPermitsPerMinute}, {CostlyPermitsPerMinute}, {FilePermitsPerMinute} and {RequestsAtOnce}.");
        }

        if (RequestsWaiting < 0)
        {
            throw new InvalidOperationException($"{SectionName}:{nameof(RequestsWaiting)} must be at least 0; it is {RequestsWaiting}.");
        }
    }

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

    /// <summary>The limit on the client's files, counted by address alone, as they are served before sign-in is read.</summary>
    internal PartitionedRateLimiter<HttpContext> FileLimiter() =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
            RateLimitPartition.GetFixedWindowLimiter(Address(context), _ => PerMinute(FilePermitsPerMinute)));

    /// <summary>Who is asking: the signed-in person, else the address the request came from, as the listed proxies give it.</summary>
    private static string Requester(HttpContext context)
    {
        var person = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.Identity?.Name;
        return context.User.Identity?.IsAuthenticated == true && person is not null ? $"person:{person}" : Address(context);
    }

    private static string Address(HttpContext context) => $"address:{AddressKey(context.Connection.RemoteIpAddress)}";

    /// <summary>
    /// What an address is counted by. An IPv6 address counts by its first 64 bits, since a home or a server is given that
    /// many at once and could otherwise take a fresh address, and a fresh limit, for every request. An IPv4 address
    /// written as IPv6 counts as itself.
    /// </summary>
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
