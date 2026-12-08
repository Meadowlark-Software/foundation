using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.SignIn;

/// <summary>The package's log messages, each with an ID of its own.</summary>
/// <remarks>Static because the logging source generator needs partial static methods.</remarks>
internal static partial class SignInLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Anyone may sign in as anyone, by name alone, at {Path}, as SignIn:OpenId:Authority is not set; set it and SignIn:OpenId:ClientId to sign people in through an OpenID Connect provider")]
    public static partial void DevelopmentSignIn(ILogger logger, string path);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "A sign-in through the OpenID Connect provider failed, and the person was sent back signed out: {Reason}")]
    public static partial void OpenIdSignInFailed(ILogger logger, string reason);
}
