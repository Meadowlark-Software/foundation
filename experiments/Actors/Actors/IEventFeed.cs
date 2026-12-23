namespace Meadowlark.Foundation.Actors;

/// <summary>Defines the events one kind of actor is given, whatever their types.</summary>
internal interface IEventFeed
{
    /// <summary>Gets the name of the kind.</summary>
    string Kind { get; }

    string Stream { get; }

    bool ReadsFromTheFirst { get; }

    /// <summary>Finds whom an event is for, and how to give it to each.</summary>
    /// <exception cref="FormatException">The event cannot be read.</exception>
    IReadOnlyList<(string Key, Func<CommandId, CancellationToken, ValueTask<DeliveryOutcome>> Give)> Read(LoggedEvent logged);
}
