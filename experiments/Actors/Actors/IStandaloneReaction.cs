namespace Meadowlark.Foundation.Actors;

/// <summary>A reaction that takes no messages and remembers nothing. The generator adds it to a class marked with <see cref="ReactionAttribute{TKey}"/>.</summary>
/// <remarks>It is a saved actor all the same, so what it sends arrives, and it handles each event once.</remarks>
public interface IStandaloneReaction : ISavedActor<NoMessages, NoState>
{
    NoState IStateful<NoState>.State => new();

    ValueTask ISavedActor<NoMessages, NoState>.Receive(NoMessages message, ISavedContext<NoMessages> context) =>
        throw new System.Diagnostics.UnreachableException("A message was given to an actor that takes none.");

    void IStateful.WriteState(WireWriter writer)
    {
        writer.Json.WriteStartObject();
        writer.Json.WriteEndObject();
    }

    void IStateful.ReadState(WireReader reader)
    {
        // There is nothing to read.
    }
}
