using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class SessionKeysTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OutsideDevelopmentSignInWithNoPlaceForItsKeysIsRefused()
    {
        await using var site = SignInSite("Staging", NameNoPlace);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => site.StartAsync(Token));

        Assert.Contains("Nothing says where the data protection keys", refused.Message, StringComparison.Ordinal);
        Assert.Contains("Staging", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task KeysKeptOnlyInTheProcessAreRefusedToo()
    {
        await using var site = SignInSite("Production", builder =>
        {
            NameNoPlace(builder);
            builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => site.StartAsync(Token));
    }

    [Fact]
    public async Task InDevelopmentSignInNeedsNoPlaceForItsKeys()
    {
        await using var site = SignInSite("Development", NameNoPlace);

        Assert.Null(await Record.ExceptionAsync(() => site.StartAsync(Token)));
    }

    [Fact]
    public async Task WithoutSignInThereAreNoSessionKeysToKeep()
    {
        await using var site = WebSite.Create(app => app.UseWebDefaults(), register: NameNoPlace);

        Assert.Null(await Record.ExceptionAsync(() => site.StartAsync(Token)));
    }

    [Fact]
    public async Task ADirectoryNamedForTheKeysStarts()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            await using var site = SignInSite("Production", builder =>
            {
                NameNoPlace(builder);
                builder.Services.AddDataProtection().PersistKeysToFileSystem(directory);
            });

            Assert.Null(await Record.ExceptionAsync(() => site.StartAsync(Token)));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static LoopbackSite SignInSite(string environment, Action<WebApplicationBuilder> register) =>
        WebSite.Create(app => app.UseWebDefaults(), environment, register: builder =>
        {
            builder.AddCookieSignIn();
            register(builder);
        });

    // The test site names a place of its own; a service that names none has none.
    private static void NameNoPlace(WebApplicationBuilder builder) =>
        builder.Services.Configure<KeyManagementOptions>(keys => keys.XmlRepository = null);
}
