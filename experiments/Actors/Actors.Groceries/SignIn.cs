using System.Security.Claims;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.SignIn.DependencyInjection;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Caching.Distributed;

namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Lets in those on the list of <see cref="People"/>, through whichever provider the settings name.</summary>
/// <remarks>Static: it only registers services.</remarks>
internal static partial class SignIn
{
    // A phone in a store is no place to sign in again.
    private static readonly TimeSpan LongestUnused = TimeSpan.FromDays(90);
    private static readonly TimeSpan Longest = TimeSpan.FromDays(365);

    public static void AddPeople(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<People>();
        builder.AddPersonCheck<People>();
        builder.Services.AddSingleton<IDistributedCache, SafeNotes>();
        builder.Services.AddDataProtection().SetApplicationName("groceries");
        builder.Services.AddOptions<KeyManagementOptions>().Configure<IActors>((keys, actors) => keys.XmlRepository = new SafeKeys(actors));

        builder.AddCookieSignIn(sessions => sessions with { IdleTimeout = LongestUnused, MaxAge = Longest }, KeepWhenClosed);
        builder.AddOpenIdSignIn(
            provider => provider with { NameClaim = "given_name", FallbackNameClaim = "name" },
            options =>
            {
                options.Scope.Add("email");
                options.Events.OnTokenValidated = AdmitAsync;
            });
    }

    private static void KeepWhenClosed(CookieAuthenticationOptions options) => options.Events.OnSigningIn = context =>
    {
        context.Properties.IsPersistent = true;
        return Task.CompletedTask;
    };

    private static Task AdmitAsync(TokenValidatedContext context)
    {
        var person = context.Principal ?? new ClaimsPrincipal();
        var isTheirs = context.SecurityToken.Claims.Any(each => each.Type == "email_verified" && bool.TryParse(each.Value, out var isVerified) && isVerified);
        if (isTheirs && context.SecurityToken.Claims.FirstOrDefault(each => each.Type == "email") is { } email)
        {
            person.Identities.First().AddClaim(new Claim(ClaimTypes.Email, email.Value));
        }

        var services = context.HttpContext.RequestServices;
        if (!services.GetRequiredService<People>().May(person))
        {
            LogRefused(services.GetRequiredService<ILogger<People>>(), person.PersonKey(), isTheirs);
            context.Fail("They are not on the list of people who may use the app.");
        }

        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Someone whose ID is '{Key}' is not in the setting 'People', by that ID or by a verified email address (they have one: {IsVerified}).")]
    private static partial void LogRefused(ILogger logger, string? key, bool isVerified);
}
