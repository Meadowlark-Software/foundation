namespace Meadowlark.Foundation.Actors.Web;

/// <summary>The actor in which an app keeps what it must remember of its sessions.</summary>
/// <remarks>Static: it holds nothing.</remarks>
public static class ActorSessions
{
    /// <summary>The one key, as an app has one such actor.</summary>
    internal const string Key = "app";

    /// <summary>Serves the actor, for a test. An app has <see cref="ActorsWebApplicationBuilderExtensions.AddActorSessions"/> do it.</summary>
    /// <param name="actors">What runs the actors.</param>
    public static void Serve(IActorHost actors) => actors.Serve(SessionSafeMessage.Kind, _ => new SessionSafe());
}
