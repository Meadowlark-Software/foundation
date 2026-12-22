namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>A parameter of a case's constructor.</summary>
/// <param name="Name">The name the method gives it.</param>
/// <param name="Type">Its fully qualified type.</param>
/// <param name="IsReply">Whether it is the reply channel, which the method supplies.</param>
internal sealed record HelperParameter(string Name, string Type, bool IsReply);
