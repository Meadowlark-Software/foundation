namespace Meadowlark.Foundation.Actors;

/// <summary>Lets a method of an actor wait for another actor, which <c>ACT012</c> otherwise reports.</summary>
/// <remarks>
/// An actor handles nothing else while it waits. If the other actor, or one it waits for in turn, waits for this one, all
/// of them stall until a timeout. So mark only a method whose other actor never waits for this one, such as a child that
/// waits for nobody.
/// </remarks>
[AttributeUsage(AttributeTargets.Method)]
public sealed class MayWaitAttribute : Attribute;
