namespace Meadowlark.Foundation.Web.SignIn;

/// <summary>Represents what <c>AddOpenIdSignIn</c> registered, so <c>MapSession</c> can map the sign-in endpoints.</summary>
internal sealed record OpenIdSignIn(SignInWay Way, OpenIdSignInSettings Settings);
