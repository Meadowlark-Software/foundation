namespace Meadowlark.Foundation.Actors;

/// <summary>Marks an actor that does something when an event happens, such as to send another a message.</summary>
/// <typeparam name="TEvent">The union of events, which must be a case of the actor's protocol.</typeparam>
/// <typeparam name="TKey">The type of the actor's keys.</typeparam>
/// <remarks>
/// It is given the events added after its kind was first served, and never the older ones, for which it is too late. One that keeps
/// its state handles each event once, and another at least once.
/// </remarks>
public interface IReaction<in TEvent, out TKey> : IReadsEvents<TEvent, TKey>;
