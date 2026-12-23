namespace Meadowlark.Foundation.Actors;

/// <summary>Marks an actor whose state is worked out from events alone, from the first there ever was.</summary>
/// <typeparam name="TEvent">The union of events, which must be a case of the actor's protocol.</typeparam>
/// <typeparam name="TKey">The type of the actor's keys.</typeparam>
/// <remarks>
/// It handles each event once. It can be worked out again at any time by serving it as another kind, see
/// <see cref="ActorKind{TMessage, TKey}.As"/>. So it may do nothing else: its handlers get no context, and every other message of
/// its protocol must be an <see cref="IQuestion{TReply}"/>, or the build fails.
/// </remarks>
public interface IProjection<in TEvent, out TKey> : IReadsEvents<TEvent, TKey>;
