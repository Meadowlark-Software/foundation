namespace Meadowlark.Foundation.Actors;

/// <summary>Says that an actor which keeps its state may lose this field or property when it stops, restarts or fails.</summary>
/// <remarks>For what can be made again, such as a cache. Without it, one that can change fails the build with ACT008.</remarks>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class NotSavedAttribute : Attribute;
