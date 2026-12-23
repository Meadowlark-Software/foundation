using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.SignIn;

// Static because the logging source generator needs partial static methods.

/// <summary>Provides the package's log messages, each with its own event ID.</summary>
internal static partial class SignInLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Anyone may sign in as anyone, by name alone, at {Path}, because SignIn:OpenId:Authority is not set. To use an OpenID Connect provider, set it and SignIn:OpenId:ClientId.")]
    public static partial void DevelopmentSignIn(ILogger logger, string path);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "A sign-in through the OpenID Connect provider failed, and the person was sent back signed out: {Reason}")]
    public static partial void OpenIdSignInFailed(ILogger logger, string reason);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Warning,
        Message = "Refused the sign-in of the person whose sub is '{Subject}', because SignIn:OpenId:AllowedPeople lists neither it nor an email address the provider verified as theirs. To let them in, list one of them.")]
    public static partial void SignInRefused(ILogger logger, string? subject);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Warning,
        Message = "Ended a session of the person whose sub is '{Subject}', because SignIn:OpenId:AllowedPeople lists neither it nor the verified email address they signed in with.")]
    public static partial void SessionRefused(ILogger logger, string? subject);
}
