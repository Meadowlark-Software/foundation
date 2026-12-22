namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>A jar that counts coins in an object of its own, where ACT008 does not see that they are not saved.</summary>
internal sealed partial class HidingJar : IActor<JarMessage>, IStateful<JarState>
{
    private readonly Pocket _pocket = new();

    public JarState State { get; private set; } = new(0);

    private void Handle(Put put) => _pocket.Coins += put.Coins;

    private static void Handle(PutLater later)
    {
        // Not used.
    }

    private static void Handle(Pour pour)
    {
        // Not used.
    }

    private int Handle(Count request) => _pocket.Coins;

    private static int Handle(CountOf request) => 0;

    private sealed class Pocket
    {
        public int Coins { get; set; }
    }

    private static bool Handle(Take take) => false;
}
