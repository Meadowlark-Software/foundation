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
        Message = "Anyone may sign in as anyone, by name alone, at {Path}, as SignIn:OpenId:Authority is not set; set it and SignIn:OpenId:ClientId to sign people in through an OpenID Connect provider")]
    public static partial void DevelopmentSignIn(ILogger logger, string path);

    [LoggerMessage(
        EventId = 5,
        Level = LogLevel.Warning,
        Message = "A sign-in through the OpenID Connect provider failed, and the person was sent back signed out: {Reason}")]
    public static partial void OpenIdSignInFailed(ILogger logger, string reason);
}
