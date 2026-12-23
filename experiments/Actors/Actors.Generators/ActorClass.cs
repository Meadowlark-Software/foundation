namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>An actor class that can have its Receive generated.</summary>
/// <param name="Namespace">The class's namespace, empty for the global one.</param>
/// <param name="Name">The class's name.</param>
/// <param name="Protocol">The protocol's fully qualified name, with <c>global::</c>.</param>
/// <param name="Handlers">The handlers, in the order of the protocol's cases.</param>
internal sealed record ActorClass(string Namespace, string Name, string Protocol, EquatableArray<Handler> Handlers)
{
    /// <summary>Gets what sort of actor it is.</summary>
    public ActorSort Sort { get; init; }

    /// <summary>Gets how it is given events, if it is.</summary>
    public EventReaderClass? Reads { get; init; }

    /// <summary>Gets the unions of events it publishes, as generated code names them.</summary>
    public EquatableArray<string> Publishes { get; init; }
}
