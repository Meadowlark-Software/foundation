namespace Meadowlark.Foundation.Actors.Web;

/// <summary>Actors for the app's node to serve.</summary>
internal sealed record ServedActors(Action<IActorHost, IServiceProvider> Serve);
