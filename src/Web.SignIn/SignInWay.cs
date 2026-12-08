namespace Meadowlark.Foundation.Web.SignIn;

/// <summary>How <c>AddOpenIdSignIn</c> signs people in, which decides the endpoints <c>MapSession</c> adds.</summary>
internal enum SignInWay
{
    /// <summary>Through the OpenID Connect provider the settings name.</summary>
    OpenId,

    /// <summary>By the name a person gives, in development with no provider set.</summary>
    Development,

    /// <summary>Not at all: the build that writes the API's OpenAPI document, which has no provider and signs no one in.</summary>
    None,
}
