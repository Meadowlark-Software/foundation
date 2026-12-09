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

    [LoggerMessage(
        EventId = 5,
        Level = LogLevel.Warning,
        Message = "The sign-outs could not be read from the distributed cache, so a session stands by its age alone")]
    public static partial void SignOutsUnread(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 6,
        Level = LogLevel.Error,
        Message = "A sign-out could not be written to the distributed cache: the browser signing out lost its cookie, but the person's other sessions still stand")]
    public static partial void SignOutNotRecorded(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 7,
        Level = LogLevel.Warning,
        Message = "A sign-out in the distributed cache was {Value}, not a time in round-trip form, so the session it was read for was refused")]
    public static partial void SignOutUnreadable(ILogger logger, string value);
}
