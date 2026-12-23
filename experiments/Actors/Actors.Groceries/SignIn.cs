using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.SignIn.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Caching.Distributed;

namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Lets in those the settings name, through whichever provider the settings name, and keeps them signed in.</summary>
/// <remarks>Static: it only registers services.</remarks>
internal static class SignIn
{
    // A phone in a store is no place to sign in again.
    private static readonly TimeSpan LongestUnused = TimeSpan.FromDays(90);
    private static readonly TimeSpan Longest = TimeSpan.FromDays(365);

    public static void AddPeople(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IDistributedCache, SafeNotes>();
        builder.Services.AddDataProtection().SetApplicationName("groceries");
        builder.Services.AddOptions<KeyManagementOptions>().Configure<IActors>((keys, actors) => keys.XmlRepository = new SafeKeys(actors));

        builder.AddCookieSignIn(sessions => sessions with { IsPersistent = true, IdleTimeout = LongestUnused, MaxAge = Longest });
        builder.AddOpenIdSignIn(provider => provider with
        {
            NameClaim = "given_name",
            FallbackNameClaim = "name",

            // With no list, anyone whom the provider knows would get in. With an empty one, the app does not start.
            AllowedPeople = provider.AllowedPeople ?? [],
        });
    }
}
