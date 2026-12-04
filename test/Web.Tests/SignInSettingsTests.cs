using Meadowlark.Foundation.Web.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class SignInSettingsTests
{
    [Theory]
    [InlineData("00:00:00", "12:00:00")]
    [InlineData("13:00:00", "12:00:00")]
    public void AnIdleTimeoutThatIsNotAboveZeroOrIsLongerThanTheAgeLimitStopsTheStart(string idleTimeout, string maxAge)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SignIn:IdleTimeout"] = idleTimeout,
            ["SignIn:MaxAge"] = maxAge,
        });

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddCookieSignIn());

        Assert.Contains("SignIn:IdleTimeout must be above zero", exception.Message, StringComparison.Ordinal);
    }
}
