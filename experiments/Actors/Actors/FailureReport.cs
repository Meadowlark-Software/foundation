namespace Meadowlark.Foundation.Actors;

/// <summary>Where every failure of an actor is told, by whichever part of the runtime sees it.</summary>
internal sealed class FailureReport
{
    private readonly Action<ActorPath, Exception> _failed;

    /// <param name="failed">What is told, which whoever makes the system or node gives.</param>
    public FailureReport(Action<ActorPath, Exception> failed)
    {
        _failed = failed;
    }

    public void Tell(ActorPath actor, Exception error)
    {
        try
        {
            _failed(actor, error);
        }
#pragma warning disable CA1031 // A report that cannot be made must not stop the actor it is about, and there is nobody else to tell.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }
}
