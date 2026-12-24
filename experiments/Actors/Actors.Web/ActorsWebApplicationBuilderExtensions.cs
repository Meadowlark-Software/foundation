using Meadowlark.Foundation.Actors.Nats;
using Meadowlark.Foundation.Platform;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NATS.Client.Core;

namespace Meadowlark.Foundation.Actors.Web;

/// <summary>Runs actors in a web app.</summary>
/// <remarks>Static: it only registers services.</remarks>
public static partial class ActorsWebApplicationBuilderExtensions
{
    /// <summary>
    /// Runs actors in the app, on the NATS server that the section <c>Nats</c> names. The app gets an <see cref="IActors"/> to reach them with.
    /// They run before the app takes requests, and until it has answered the last.
    /// </summary>
    /// <param name="builder">The app's builder.</param>
    /// <param name="application">The application's name, the same for each process of it: letters, digits, and hyphens. It is what its data is found by.</param>
    /// <param name="serve">Serves each kind, once, as the app starts.</param>
    /// <param name="configure">Changes the node's options, or <see langword="null"/> to leave them.</param>
    /// <returns>The builder.</returns>
    /// <exception cref="InvalidOperationException">A setting is wrong, or the app has actors already.</exception>
    /// <remarks>
    /// The node is named after the computer or container, so that a new version can start while the old one still runs. What an actor
    /// throws is logged. If another process takes the node's name, the app stops.
    /// </remarks>
    public static IHostApplicationBuilder AddNatsActors(
        this IHostApplicationBuilder builder, string application, Action<IActorHost> serve, Func<ActorNodeOptions, ActorNodeOptions>? configure = null) =>
        builder.AddNatsActors(application, (actors, _) => serve(actors), configure);

    /// <summary>Runs actors that need the app's services, as the other <c>AddNatsActors</c> does.</summary>
    /// <param name="builder">The app's builder.</param>
    /// <param name="application">The application's name, the same for each process of it: letters, digits, and hyphens. It is what its data is found by.</param>
    /// <param name="serve">Serves each kind, once, as the app starts, given the app's services.</param>
    /// <param name="configure">Changes the node's options, or <see langword="null"/> to leave them.</param>
    /// <returns>The builder.</returns>
    /// <exception cref="InvalidOperationException">A setting is wrong, or the app has actors already.</exception>
    public static IHostApplicationBuilder AddNatsActors(
        this IHostApplicationBuilder builder,
        string application,
        Action<IActorHost, IServiceProvider> serve,
        Func<ActorNodeOptions, ActorNodeOptions>? configure = null)
    {
        if (builder.Services.Any(each => each.ServiceType == typeof(IActors)))
        {
            throw new InvalidOperationException("The app has actors already. Serve all of them in one call.");
        }

        var settings = NatsSettings.Read(builder.Configuration);
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.TryAddSingleton<IEnvironment, ProcessEnvironment>();
        builder.Services.TryAddSingleton<INatsConnection>(_ => new NatsConnection(
            new NatsOpts { Url = settings.Url, AuthOpts = new NatsAuthOpts { Creds = settings.Credentials } }));
        builder.Services.AddSingleton(services => Create(services, application, settings, configure));
        builder.Services.AddSingleton<IActors>(services => services.GetRequiredService<ActorNode>());
        builder.Services.AddSingleton(new ServedActors(serve));
        builder.Services.AddHostedService<NodeLifetime>();
        return builder;
    }

    /// <summary>
    /// Keeps the app's data protection keys, and who signed out, in an actor, so that people stay signed in when the app restarts, and
    /// those who signed out stay signed out.
    /// </summary>
    /// <param name="builder">The app's builder.</param>
    /// <returns>The builder.</returns>
    /// <remarks>
    /// The keys are kept as they are, so whoever can read the store can sign in as anyone. The app's <see cref="IDistributedCache"/> is then one for few and
    /// small entries that each last for a given time, as <c>Meadowlark.Foundation.Web</c> needs for sign-outs, and refuses any other. In a test, serve the actor
    /// with <see cref="ActorSessions.Serve"/>.
    /// </remarks>
    public static IHostApplicationBuilder AddActorSessions(this IHostApplicationBuilder builder)
    {
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(new ServedActors((actors, _) => ActorSessions.Serve(actors)));
        builder.Services.AddSingleton<IDistributedCache, ActorCache>();
        builder.Services.AddDataProtection().SetApplicationName(builder.Environment.ApplicationName);
        builder.Services.AddOptions<KeyManagementOptions>().Configure<IActors>((keys, actors) => keys.XmlRepository = new ActorKeys(actors));
        return builder;
    }

    private static ActorNode Create(IServiceProvider services, string application, NatsSettings settings, Func<ActorNodeOptions, ActorNodeOptions>? configure)
    {
        var logger = services.GetRequiredService<ILogger<ActorNode>>();
        var options = new ActorNodeOptions
        {
            Name = string.Concat(services.GetRequiredService<IEnvironment>().MachineName.Select(each => char.IsAsciiLetterOrDigit(each) ? each : '-')),
            ActorFailed = (actor, error) => LogFailed(logger, actor, error),
            Replaced = () =>
            {
                LogReplaced(logger);
                services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
            },
        };
        return new ActorNode(
            configure?.Invoke(options) ?? options,
            NatsActors.On(services.GetRequiredService<INatsConnection>(), application, settings.MostBytes),
            services.GetRequiredService<TimeProvider>());
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "{Actor} failed.")]
    private static partial void LogFailed(ILogger logger, ActorPath actor, Exception error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Another process has taken this node's name or its actors, so the app stops.")]
    private static partial void LogReplaced(ILogger logger);
}
