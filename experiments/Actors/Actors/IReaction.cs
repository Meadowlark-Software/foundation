namespace Meadowlark.Foundation.Actors;

/// <summary>An actor that does something when an event happens, such as to send another a message.</summary>
/// <typeparam name="TEvent">The union of events, marked with <see cref="EventStreamAttribute{TKey}"/>.</typeparam>
/// <remarks>
/// Its class says which actors an event is given to, with <c>static IEnumerable&lt;TKey&gt; KeysOf(TEvent given)</c>, and what is done
/// then, with <c>void Handle(TEvent given, ISavedContext context)</c>. Either may also take an <see cref="EventInfo{TKey}"/>.
/// <para>
/// One that needs nothing else is marked with <see cref="ReactionAttribute{TKey}"/>, and has no protocol and no state. One that also takes
/// messages, or remembers something, is an <see cref="ISavedActor{TMessage, TState}"/> too.
/// </para>
/// <para>
/// It is given the events added after its kind was first served, and never the older ones, for which it is too late. It handles each once.
/// </para>
/// </remarks>
public interface IReaction<TEvent>;
