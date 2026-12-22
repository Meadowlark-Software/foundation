namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>A case of a union, or a property of a record.</summary>
/// <param name="WireName">Its name in the JSON.</param>
/// <param name="Source">The case's fully qualified type, or the property's name.</param>
/// <param name="Wire">The expression for how it is written.</param>
internal sealed record WireMember(string WireName, string Source, string Wire);
