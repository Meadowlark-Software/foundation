using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web;

/// <summary>Provides the package's log messages.</summary>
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
        Message = "The sign-outs could not be read from the distributed cache, so sessions stand by their age alone for the next {SkipSeconds} seconds, when it is tried again")]
    public static partial void SignOutsUnread(ILogger logger, double skipSeconds, Exception exception);

    [LoggerMessage(
        EventId = 6,
        Level = LogLevel.Error,
        Message = "A person could not be signed out everywhere: the browser signing out lost its cookie, but their other sessions still stand")]
    public static partial void SignOutNotRecorded(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 7,
        Level = LogLevel.Warning,
        Message = "A sign-out in the distributed cache was {Value}, not a time in round-trip form, so the session it was read for was refused")]
    public static partial void SignOutUnreadable(ILogger logger, string value);

    [LoggerMessage(
        EventId = 8,
        Level = LogLevel.Warning,
        Message = "No IDistributedCache every instance shares is registered, so a sign-out ends the person's other sessions only on this instance; if the service runs as more than one, register one, such as Redis's, or keep the sessions in the database with AddPostgresSessions")]
    public static partial void SignOutsInProcess(ILogger logger);

    [LoggerMessage(
        EventId = 9,
        Level = LogLevel.Warning,
        Message = "The roles of a person could not be found out; the roles last known, if recent, serve until the source answers")]
    public static partial void PersonRolesUnanswered(ILogger logger, Exception exception);
}
