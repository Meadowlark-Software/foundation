namespace Meadowlark.Foundation.Actors;

/// <summary>Defines a context that knows which event is being handled.</summary>
internal interface IGivenEvent
{
    /// <summary>Gets what is known of the event, or <see langword="null"/> if what is handled came from no stream.</summary>
    GivenEvent? Event { get; }
}
