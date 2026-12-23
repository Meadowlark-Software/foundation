namespace Meadowlark.Foundation.Actors;

/// <summary>Which events a class of actors is given, whatever their types and the type of the actors' keys.</summary>
public abstract class EventReading
{
    private protected EventReading(string stream, bool isFromTheFirst)
    {
        Stream = stream;
        IsFromTheFirst = isFromTheFirst;
    }

    /// <summary>Gets the name of the stream.</summary>
    internal string Stream { get; }

    /// <summary>Gets a value indicating whether the events there already are given too.</summary>
    internal bool IsFromTheFirst { get; }
}
