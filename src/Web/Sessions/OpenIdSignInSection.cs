using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// The <c>SignIn:OpenId</c> section, which Meadowlark.Foundation.Web.SignIn reads and checks, so the check of the
/// <c>SignIn</c> section leaves it to that package.
/// </summary>
internal sealed class OpenIdSignInSection
{
    public IConfigurationSection? OpenId { get; init; }
}
