namespace Meadowlark.Foundation.Actors;

/// <summary>The restarts an actor has taken, so a directive's limit within its window can be kept.</summary>
internal sealed class RestartBudget
{
    private readonly Queue<long> _restarts = new();
    private readonly TimeProvider _time;

    public RestartBudget(TimeProvider time)
    {
        _time = time;
    }

    public bool TryTake(SupervisorDirective.Restart restart)
    {
        if (restart.MaxRestarts == int.MaxValue)
        {
            return true;
        }

        while (_restarts.Count > 0 && _time.GetElapsedTime(_restarts.Peek()) >= restart.Within)
        {
            _restarts.Dequeue();
        }

        if (_restarts.Count >= restart.MaxRestarts)
        {
            return false;
        }

        _restarts.Enqueue(_time.GetTimestamp());
        return true;
    }
}
