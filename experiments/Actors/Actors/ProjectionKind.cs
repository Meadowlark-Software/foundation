namespace Meadowlark.Foundation.Actors;

/// <summary>A kind of projection, whose answers can be waited for until they have what an actor did.</summary>
/// <typeparam name="TMessage">The questions it answers.</typeparam>
/// <typeparam name="TKey">The key's type.</typeparam>
/// <remarks>The generator makes one for each union marked with <see cref="ProjectionAttribute{TKey}"/>, as its static <c>Kind</c>.</remarks>
public sealed class ProjectionKind<TMessage, TKey> : ActorKind<TMessage, TKey>
{
    /// <summary>Initializes a new instance of the <see cref="ProjectionKind{TMessage, TKey}"/> class.</summary>
    /// <param name="name">The kind's name.</param>
    /// <param name="key">How its keys are written.</param>
    /// <param name="wire">How its questions are written.</param>
    /// <param name="replies">How the replies to them are written.</param>
    public ProjectionKind(string name, ActorKey<TKey> key, IWireValue<TMessage> wire, WireReplies replies)
        : base(name, key, wire, replies)
    {
    }

    /// <summary>Makes a kind of the same questions under another name, whose actors are others than this one's.</summary>
    /// <param name="name">The name: lowercase letters, digits, and hyphens.</param>
    /// <returns>The kind.</returns>
    /// <remarks>
    /// Serve the projection as that too to work it out again from the first event, such as after a fix, while the old one still
    /// answers. Every node must be given the same name.
    /// </remarks>
    /// <exception cref="ArgumentException">The name has other characters, or none.</exception>
    public new ProjectionKind<TMessage, TKey> As(string name) => new(CheckedName(name), Key, Wire, Replies);
}
