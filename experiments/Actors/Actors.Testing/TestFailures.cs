namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>
/// The failures of one test's actors that the test has not looked at. One on a message that is tried again counts only
/// if that message goes on failing.
/// </summary>
internal sealed class TestFailures
{
    // As many as a node takes to report that a message is stuck.
    private const int Tries = 10;

    private readonly Lock _gate = new();
    private readonly List<ActorFailure> _failures = [];
    private readonly Dictionary<(ActorPath Actor, CommandId Command), (int Count, Exception Last)> _retried = [];
    private readonly HashSet<ActorPath> _failedBefore = [];

    // Those in the failures now, as a message may fail many times more before the test looks.
    private readonly HashSet<(ActorPath Actor, CommandId Command)> _stuck = [];

    /// <summary>Notes what a node says of an actor that stopped, or of a message that is stuck.</summary>
    public void Add(ActorPath actor, Exception error)
    {
        lock (_gate)
        {
            // What a handler threw each time is counted here already, and says more. One set aside, which has a cause, is not tried again.
            var isCounted = error is MessageStuckException { InnerException: null } && _failedBefore.Contains(actor);
            if (!isCounted)
            {
                AddOnce(actor, error);
            }
        }
    }

    /// <summary>Notes that a handler failed.</summary>
    /// <param name="actor">The actor.</param>
    /// <param name="command">The message, if it is one that is tried again.</param>
    /// <param name="error">What it threw.</param>
    /// <returns>Whether the actor is to blame, rather than the test kit.</returns>
    public bool Fail(ActorPath actor, CommandId? command, Exception error)
    {
        if (error is SimulatedFailureException)
        {
            return false;
        }

        lock (_gate)
        {
            if (command is null)
            {
                AddOnce(actor, error);
                return true;
            }

            _failedBefore.Add(actor);
            var count = _retried.GetValueOrDefault((actor, command)).Count + 1;
            if (count < Tries)
            {
                _retried[(actor, command)] = (count, error);
            }
            else
            {
                _retried.Remove((actor, command));
                if (_stuck.Add((actor, command)))
                {
                    AddOnce(actor, error);
                }
            }

            return true;
        }
    }

    /// <summary>Forgets the failures of a message that is now handled.</summary>
    public void Forgive(ActorPath actor, CommandId command)
    {
        lock (_gate)
        {
            _retried.Remove((actor, command));
        }
    }

    /// <summary>Takes the failures that count.</summary>
    /// <param name="isSettled">Whether nothing sent is left to handle, so that what has not succeeded by now will not be tried again.</param>
    public IReadOnlyList<ActorFailure> Take(bool isSettled)
    {
        lock (_gate)
        {
            if (isSettled)
            {
                // The replies to what an actor sent are all handled by now. A command that a test gave is the test's to give again.
                foreach (var ((actor, command), (_, last)) in _retried)
                {
                    if (!command.Source.StartsWith($"{actor}@", StringComparison.Ordinal))
                    {
                        AddOnce(actor, last);
                    }
                }

                _retried.Clear();
            }

            ActorFailure[] taken = [.. _failures];
            _failures.Clear();
            _stuck.Clear();
            return taken;
        }
    }

    // An actor that its supervision stops for an error may report that error again.
    private void AddOnce(ActorPath actor, Exception error)
    {
        if (error is not SimulatedFailureException && !_failures.Exists(failure => ReferenceEquals(failure.Error, error)))
        {
            _failures.Add(new ActorFailure(actor, error));
        }
    }
}
