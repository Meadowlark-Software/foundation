namespace Meadowlark.Foundation.Actors;

/// <summary>Marks an actor whose state is worked out from events alone, from the first there ever was.</summary>
/// <typeparam name="TEvent">The union of events, which must be a case of the actor's protocol.</typeparam>
/// <typeparam name="TKey">The type of the actor's keys.</typeparam>
/// <remarks>
/// Its class says which actors an event is given to, with <c>static IEnumerable&lt;TKey&gt; KeysOf(TEvent given)</c>. That may also take
/// an <see cref="EventInfo{TKey}"/>, as may its handler of the events, and the build fails without it.
/// <para>
/// It handles each event once. It can be worked out again at any time by serving it as another kind, see
/// <see cref="ActorKind{TMessage, TKey}.As"/>. So it may do nothing else, and must come out the same each time, or the build fails:
/// its handlers get no context, its constructor takes only its key, it does not use the time or anything random, and every other
/// message of its protocol must be an <see cref="IQuestion{TReply}"/>.
/// </para>
/// </remarks>
public interface IProjection<TEvent, TKey>;
