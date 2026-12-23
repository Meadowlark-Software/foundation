namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Takes the failures that a test causes, but sees in another way.</summary>
/// <remarks>Static: it keeps nothing.</remarks>
internal static class Ignored
{
    public static void Failure(ActorPath actor, Exception error)
    {
        // The test looks at what the failure does.
    }
}
