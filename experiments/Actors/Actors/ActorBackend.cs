namespace Meadowlark.Foundation.Actors;

/// <summary>What the nodes of one application share: the way between them, and where they keep things.</summary>
/// <param name="Transport">The way between the nodes.</param>
/// <param name="Store">Where actors keep their states, and nodes find each other.</param>
/// <param name="Events">Where the events that actors publish, and are given, are kept, or null if none does.</param>
public sealed record ActorBackend(IActorTransport Transport, INodeStore Store, IEventLog? Events = null);
