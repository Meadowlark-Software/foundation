namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>How a record is read from the JSON of what it was before.</summary>
/// <param name="Version">Which version the record is now, 2 or more.</param>
/// <param name="Old">The fully qualified type of the version before.</param>
/// <param name="Wire">The expression for how that one is read.</param>
internal sealed record WireUpgrade(int Version, string Old, string Wire);
