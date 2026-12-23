using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Jobs;
using Meadowlark.Foundation.Jobs.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Sessions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that store signed-in sessions in a Postgres context instead of the cookie.</summary>
public static class SessionHostApplicationBuilderExtensions
{
    /// <summary>The default name of the job that removes expired sessions, as used on the job board and in the <c>Jobs</c> settings.</summary>
    public const string SweeperJobName = "session-sweeper";

    /// <summary>
    /// Stores the cookie scheme's sessions, such as <c>AddCookieSignIn</c>'s in <c>Meadowlark.Foundation.Web</c>, in the
    /// sessions table of <typeparamref name="TContext"/>, so the cookie holds only a key.
    /// </summary>
    /// <typeparam name="TContext">The context, registered with <c>AddPostgresContext</c>, that holds the sessions.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">Sessions are already kept in a context.</exception>
    /// <remarks>
    /// <para>
    /// Each request reads its session's row. Ending a session deletes the row, so it ends in every browser that holds a
    /// copy of the cookie. The tickets are protected with data protection, whose keys every process must share, as
    /// <c>AddPostgresDataProtection</c> arranges.
    /// </para>
    /// <para>
    /// It registers an <see cref="IPersonSignOuts"/> that deletes all of a person's rows, in place of any other, whether
    /// called before or after <c>AddCookieSignIn</c>. Signing out with <c>AddCookieSignIn</c> then also ends the person's
    /// other sessions, on every instance, without an <c>IDistributedCache</c>.
    /// </para>
    /// <para>
    /// With <c>AddCookieSignIn</c>, signing in on a request that already carries a session ends that session and gives
    /// the new one its own key, which a cookie planted beforehand does not hold. An app with its own cookie scheme must
    /// call <c>HttpContext.SignOutAsync</c> before signing in, or the old key opens the new session.
    /// </para>
    /// <para>
    /// It registers a scheduled job named <see cref="SweeperJobName"/> that removes expired sessions, with the default
    /// <see cref="SessionSettings"/>. The job does not run in the build that writes the OpenAPI document. The context's
    /// model must call <see cref="SessionModelBuilderExtensions.HasSessions"/>, or the host fails to start with an
    /// <see cref="OptionsValidationException"/>.
    /// </para>
    /// </remarks>
    public static IHostApplicationBuilder AddPostgresSessions<TContext>(this IHostApplicationBuilder builder)
        where TContext : DbContext =>
        builder.AddPostgresSessions<TContext>(new SessionSettings());

    /// <summary>
    /// Stores the cookie scheme's sessions in <typeparamref name="TContext"/> as
    /// <see cref="AddPostgresSessions{TContext}(IHostApplicationBuilder)"/> does, with the given sweeper settings.
    /// </summary>
    /// <typeparam name="TContext">The context, registered with <c>AddPostgresContext</c>, that holds the sessions.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <param name="settings">The settings of the job that removes expired sessions.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">
    /// Sessions are already kept in a context, or a value of <paramref name="settings"/> is out of range.
    /// </exception>
    public static IHostApplicationBuilder AddPostgresSessions<TContext>(this IHostApplicationBuilder builder, SessionSettings settings)
        where TContext : DbContext
    {
        var check = new SettingsCheck("Sessions");
        settings.Check(check);
        SettingsCheck.ThrowIfAny(check);
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(SessionSettings)))
        {
            throw new InvalidOperationException($"Sessions are already kept in a context; {typeof(TContext).Name} cannot keep them too.");
        }

        builder.Services.AddPostgresServices();
        builder.Services.AddDataProtection();
        builder.Services.AddSingleton<ContextTicketStore<TContext>>();
        // Replace, because AddCookieSignIn registers its own IPersonSignOuts if called first. Called later, it keeps this one.
        builder.Services.Replace(ServiceDescriptor.Singleton<IPersonSignOuts, ContextPersonSignOuts<TContext>>());
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<CookieAuthenticationOptions>, ContextSessionsValidation<TContext>>());
        builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<ContextTicketStore<TContext>>((options, store) => options.SessionStore = store)
            .ValidateOnStart();
        builder.Services.AddSingleton(settings);
        builder.Services.AddScheduledJob<SessionSweeperJob<TContext>>(new JobSchedule
        {
            Name = settings.SweeperJobName,
            Description = $"Removes expired sessions from {typeof(TContext).Name}.",
            RetryAfterFailure = settings.RetryAfterFailure,
        });
        return builder;
    }
}
