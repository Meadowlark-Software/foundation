using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Represents the <c>SignIn:OpenId</c> section, so validation of the <c>SignIn</c> section leaves it to
/// Meadowlark.Foundation.Web.SignIn.
/// </summary>
internal sealed class OpenIdSignInSection
{
    public IConfigurationSection? OpenId { get; init; }
}
