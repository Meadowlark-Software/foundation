using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// How many requests a person, or an address not signed in, may make a minute, in all and to the endpoints that sign
/// people in, where guessing passwords is what a limit stops.
/// </summary>
internal sealed record RateLimitSettings
{
    public const string SectionName = "RateLimits";

    /// <summary>Requests a minute to any endpoint, for each signed-in person or address.</summary>
    public int PermitsPerMinute { get; init; } = 300;

    /// <summary>Requests a minute to an endpoint that requires <see cref="RateLimits.SignIn"/>, for each address.</summary>
    public int SignInPermitsPerMinute { get; init; } = 10;

    public void ThrowIfInvalid()
    {
        if (PermitsPerMinute < 1 || SignInPermitsPerMinute < 1)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(PermitsPerMinute)} and {SectionName}:{nameof(SignInPermitsPerMinute)} must be at least 1; they are {PermitsPerMinute} and {SignInPermitsPerMinute}.");
        }
    }

    public void ApplyTo(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = (context, _) =>
        {
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            {
                context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
            }

            return ValueTask.CompletedTask;
        };
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            RateLimitPartition.GetFixedWindowLimiter(Requester(context), _ => PerMinute(PermitsPerMinute)));
        options.AddPolicy(RateLimits.SignIn, context =>
            RateLimitPartition.GetFixedWindowLimiter(Address(context), _ => PerMinute(SignInPermitsPerMinute)));
    }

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
