namespace Meadowlark.Foundation.Web.SignIn;

/// <summary>Specifies how <c>AddOpenIdSignIn</c> signs people in, which determines the endpoints <c>MapSession</c> adds.</summary>
internal enum SignInWay
{
    /// <summary>Through the OpenID Connect provider the settings name.</summary>
    OpenId,

    /// <summary>By the name a person enters, in development with no provider set.</summary>
    Development,

    /// <summary>No sign-in, in the build that writes the API's OpenAPI document.</summary>
    None,
}
