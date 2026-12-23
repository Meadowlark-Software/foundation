using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web;

/// <summary>Provides the package's log messages.</summary>
internal static partial class WebLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "The forwarded headers from {Address} were ignored because it is not a listed proxy. To trust it, list it in ForwardedHeaders:KnownProxies or KnownNetworks.")]
    public static partial void UnlistedProxy(ILogger logger, string address);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "Refused {Method} {Path} because the browser reported that it came from {SecFetchSite}, not the site's own pages. {Unlogged} more requests were refused since the previous warning.")]
    public static partial void CrossSiteRefused(ILogger logger, string method, string path, string secFetchSite, int unlogged);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Error,
        Message = "Refused requests forwarded by {Address} because it is not a listed proxy. To trust it, list it in ForwardedHeaders:KnownProxies or KnownNetworks.")]
    public static partial void UnlistedProxyRefused(ILogger logger, string address);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Warning,
        Message = "Answered {Method} {Path} with 503 because a dependency is temporarily unavailable.")]
    public static partial void ServiceUnavailable(ILogger logger, string method, string path, Exception exception);

    [LoggerMessage(
        EventId = 5,
        Level = LogLevel.Warning,
        Message = "The sign-outs could not be read from the distributed cache. Sessions are checked by their age alone for the next {SkipSeconds} seconds, and then the cache is tried again.")]
    public static partial void SignOutsUnread(ILogger logger, double skipSeconds, Exception exception);

    [LoggerMessage(
        EventId = 6,
        Level = LogLevel.Error,
        Message = "A person could not be signed out everywhere. The browser that signed out lost its cookie, but the person's other sessions remain valid.")]
    public static partial void SignOutNotRecorded(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 7,
        Level = LogLevel.Warning,
        Message = "A sign-out in the distributed cache was {Value}, which is not a time in round-trip format. The session it was read for was refused.")]
    public static partial void SignOutUnreadable(ILogger logger, string value);

    [LoggerMessage(
        EventId = 8,
        Level = LogLevel.Warning,
        Message = "No shared IDistributedCache is registered, so a sign-out ends the person's other sessions only on this instance and only until it restarts. If the service runs as more than one instance, or its sessions outlast a restart, register a shared cache that persists, such as Redis with persistence, or keep the sessions in the database with AddPostgresSessions.")]
    public static partial void SignOutsInProcess(ILogger logger);

    [LoggerMessage(
        EventId = 9,
        Level = LogLevel.Warning,
        Message = "A person's roles could not be read. Their last known roles, if recent, are used until the source answers.")]
    public static partial void PersonRolesUnanswered(ILogger logger, Exception exception);
}
