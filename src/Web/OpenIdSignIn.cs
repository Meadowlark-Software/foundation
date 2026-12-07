namespace Meadowlark.Foundation.Web;

/// <summary>What <c>AddOpenIdSignIn</c> registered, for <c>MapSession</c> to map the endpoints that sign people in.</summary>
internal sealed record OpenIdSignIn(SignInWay Way, OpenIdSignInSettings Settings);
