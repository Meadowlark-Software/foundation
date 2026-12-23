namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>A jar that keeps no state, so it cannot tell a durable message it was given before.</summary>
internal sealed partial class LooseJar : IActor<JarMessage>
{
    [NotSaved]
    private int _coins;

    private void Handle(Put put) => _coins += put.Coins;

    private static void Handle(PutLater later)
    {
        // Not used.
    }

    private static void Handle(Pour pour)
    {
        // Not used.
    }

    private int Handle(Count request) => _coins;

    private static int Handle(CountOf request) => 0;

    private static bool Handle(Take take) => false;
}
