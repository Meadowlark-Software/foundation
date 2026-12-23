namespace Meadowlark.Foundation.Actors;

/// <summary>An ask made in this process, until its outcome is known. The first reply or refusal is the outcome.</summary>
internal sealed class PendingAsk<TReply>
{
    private readonly TaskCompletionSource<AskOutcome<TReply>> _outcome = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _gate = new();
    private readonly List<Action> _whenEnded = [];
    private bool _ended;

    public Task<AskOutcome<TReply>> Outcome => _outcome.Task;

    public void Complete(TReply reply) => _outcome.TrySetResult(new AskOutcome<TReply>.Replied(reply));

    /// <summary>Ends the ask with why there is no reply.</summary>
    public void Refuse(WireAnswer why) => _outcome.TrySetResult(why switch
    {
        WireAnswer.Failed => new AskOutcome<TReply>.Failed(),
        WireAnswer.Stopped => new AskOutcome<TReply>.NotAccepted(TellOutcomes.Stopped),
        _ => throw new ArgumentOutOfRangeException(nameof(why), why, "Expected Failed or Stopped."),
    });

    /// <summary>Has the ask throw, as its reply came but could not be read.</summary>
    public void Fail(Exception error) => _outcome.TrySetException(error);

    /// <summary>Runs an action once the ask is over, whatever its outcome, or at once if it already is.</summary>
    public void WhenEnded(Action action)
    {
        lock (_gate)
        {
            if (!_ended)
            {
                _whenEnded.Add(action);
                return;
            }
        }

        action();
    }

    public void End()
    {
        Action[] actions;
        lock (_gate)
        {
            _ended = true;
            actions = [.. _whenEnded];
            _whenEnded.Clear();
        }

        foreach (var action in actions)
        {
            action();
        }
    }
}
