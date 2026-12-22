namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>A type to write a codec for.</summary>
/// <param name="Name">The codec's class name.</param>
/// <param name="Type">The type's fully qualified name.</param>
/// <param name="IsUnion">Whether the members are cases of a union rather than properties of a record.</param>
/// <param name="Members">The cases or properties.</param>
internal sealed record WireCodec(string Name, string Type, bool IsUnion, EquatableArray<WireMember> Members);
