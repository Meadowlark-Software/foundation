using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web;

/// <summary>The package's log messages.</summary>
internal static partial class WebLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Forwarded headers from {Address} were not read, as it is not a listed proxy; list it in ForwardedHeaders:KnownProxies or KnownNetworks")]
    public static partial void UnlistedProxy(ILogger logger, string address);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "Refused {Method} {Path}: the browser said it came from {SecFetchSite}, not the site's own pages; {Unlogged} more were refused since the last of these was logged")]
    public static partial void CrossSiteRefused(ILogger logger, string method, string path, string secFetchSite, int unlogged);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Error,
        Message = "Refused requests forwarded by {Address}, as it is not a listed proxy and its headers were not read; list it in ForwardedHeaders:KnownProxies or KnownNetworks")]
    public static partial void UnlistedProxyRefused(ILogger logger, string address);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Warning,
        Message = "Answered {Method} {Path} 503, as what it needs cannot be had for now")]
    public static partial void ServiceUnavailable(ILogger logger, string method, string path, Exception exception);
}
