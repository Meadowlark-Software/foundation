using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Hosting.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Sessions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

/// <summary>Registers signed-in sessions kept in a Postgres context rather than in the cookie.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class SessionHostApplicationBuilderExtensions
{
    /// <summary>The name of the job that removes lapsed sessions, on the board and in <c>Jobs:Off</c>.</summary>
    public const string SweeperJobName = "session-sweeper";

    /// <summary>
    /// Keeps the sessions of the cookie scheme, such as <c>AddCookieSignIn</c>'s in <c>Meadowlark.Foundation.Web</c>, in
    /// the sessions table of <typeparamref name="TContext"/>, registered with <c>AddPostgresContext</c>, so the cookie holds
    /// only a key, and ending a session ends it in every browser that holds a copy. The tickets are protected by data
    /// protection, whose keys every process must share, as <c>AddPostgresDataProtection</c> does. Registers
    /// <see cref="IPersonSessions"/>, scoped, to end every session of one person, and a scheduled job, named
    /// <see cref="SweeperJobName"/>, that removes lapsed sessions hourly, except in the build that writes an API's OpenAPI
    /// document, where no scheduled job runs. The context's model must call
    /// <see cref="SessionModelBuilderExtensions.HasSessions"/>; the host fails to start, with an
    /// <see cref="OptionsValidationException"/> naming it, when it does not.
    /// </summary>
    /// <exception cref="InvalidOperationException">Sessions are already kept in a context.</exception>
    public static IHostApplicationBuilder AddPostgresSessions<TContext>(this IHostApplicationBuilder builder)
        where TContext : DbContext
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(IPersonSessions)))
        {
            throw new InvalidOperationException($"Sessions are already kept in a context; {typeof(TContext).Name} cannot keep them too.");
        }

        builder.Services.AddPostgresServices();
        builder.Services.AddDataProtection();
        builder.Services.AddSingleton<ContextTicketStore<TContext>>();
        builder.Services.AddScoped<IPersonSessions, ContextPersonSessions<TContext>>();
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<CookieAuthenticationOptions>, ContextSessionsValidation<TContext>>());
        builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<ContextTicketStore<TContext>>((options, store) => options.SessionStore = store)
            .ValidateOnStart();
        builder.Services.AddScheduledJob<SessionSweeperJob<TContext>>(new JobSchedule
        {
            Name = SweeperJobName,
            Description = $"Removes the sessions in {typeof(TContext).Name} that have lapsed.",
            RetryAfterFailure = TimeSpan.FromMinutes(5),
        });
        return builder;
    }
}
