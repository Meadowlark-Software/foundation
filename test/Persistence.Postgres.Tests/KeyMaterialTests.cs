using Meadowlark.Foundation.DataProtection;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Web.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

// A test that builds a service's host, as ProjectHost does, runs the checks of options on start. The checks of the keys
// table and of the cookie handler's options made the data protection provider, and the certificate was loaded then, so
// the host could not be built without it.
public sealed class KeyMaterialTests
{
    private static readonly PostgresContext Keyring = new() { ConnectionStringName = TestHosts.OrdersConnection, ReadinessCheck = false };

    [Fact]
    public async Task AServiceKeepingItsKeysAndSessionsInAContextPassesItsStartChecksWithNoKeyMaterial()
    {
        var builder = TestHosts.Builder("Host=unused", new()
        {
            ["DataProtection:Protection"] = "Certificate",
            ["Jobs:Off:0"] = SessionHostApplicationBuilderExtensions.SweeperJobName,
        });
        builder.AddPostgresContext<KeyringContext>(Keyring);
        builder.AddPostgresDataProtection<KeyringContext>(SharedDataProtection.FromConfiguration(builder));
        builder.AddPostgresSessions<KeyringContext>();
        builder.AddCookieSignIn();
        using var host = builder.Build();

        await host.Services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("session cookies"));
    }
}
