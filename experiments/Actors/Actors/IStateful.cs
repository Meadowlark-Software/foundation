namespace Meadowlark.Foundation.Actors;

/// <summary>An actor whose state outlives it, whatever the state's type. Implement <see cref="IStateful{TState}"/>.</summary>
public interface IStateful
{
    /// <summary>Writes the state.</summary>
    /// <param name="writer">Where to.</param>
    void WriteState(WireWriter writer);

    /// <summary>Replaces the state with one read.</summary>
    /// <param name="reader">Where from.</param>
    void ReadState(WireReader reader);
}

/// <summary>An actor whose state is loaded before its first message and saved after each message that changes it.</summary>
/// <typeparam name="TState">The state: an immutable positional record of what a message can hold, other than a reply channel.</typeparam>
/// <remarks>
/// The property needs a setter too, which can be private; a partial class then has the rest generated. Replies made while
/// handling a message are sent once the state is saved. When a handler throws or the state cannot be saved, they are
/// dropped, and the state goes back to what was last saved.
/// </remarks>
public interface IStateful<TState> : IStateful
{
    /// <summary>Gets the state. Its first value is that of an actor never saved.</summary>
    TState State { get; }
}
