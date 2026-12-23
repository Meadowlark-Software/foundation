namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>What a union that crosses between processes is for.</summary>
internal enum WireSort
{
    /// <summary>The messages of an actor.</summary>
    Protocol,

    /// <summary>The questions a projection answers.</summary>
    Projection,

    /// <summary>The events of a stream.</summary>
    Stream,
}
