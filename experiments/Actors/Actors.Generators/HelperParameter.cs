namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>A parameter of a case's constructor.</summary>
/// <param name="Name">The name the method gives it.</param>
/// <param name="Type">Its fully qualified type.</param>
internal sealed record HelperParameter(string Name, string Type);
