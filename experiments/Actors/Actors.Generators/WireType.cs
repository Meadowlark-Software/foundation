namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>How a type is written, for the code and for the record of its shape.</summary>
/// <param name="Code">The expression for its codec.</param>
/// <param name="Shape">Its shape: a primitive, a record, union or enum by name, or one of these that is optional or a list.</param>
internal sealed record WireType(string Code, string Shape);
