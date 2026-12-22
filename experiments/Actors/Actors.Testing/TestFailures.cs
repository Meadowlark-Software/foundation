namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>The failures of one test's actors that the test has not looked at.</summary>
internal sealed class TestFailures
{
    private readonly Lock _gate = new();
    private readonly List<ActorFailure> _failures = [];

    public void Add(ActorPath actor, Exception error)
    {
        lock (_gate)
        {
            // An actor that its supervision stops for an error may report that error again.
            if (error is not SimulatedFailureException && !_failures.Exists(failure => ReferenceEquals(failure.Error, error)))
            {
                _failures.Add(new ActorFailure(actor, error));
            }
        }
    }

    public IReadOnlyList<ActorFailure> Take()
    {
        lock (_gate)
        {
            ActorFailure[] taken = [.. _failures];
            _failures.Clear();
            return taken;
        }
    }
}
