namespace Meadowlark.Foundation.Actors.Tests;

internal sealed partial class Worker : IActor<WorkerMessage>, IStateful<WorkerState>
{
    public WorkerState State { get; private set; } = new([]);

    private static void Handle(StartWork start, IActorContext<WorkerMessage> context)
    {
        context.Run(start.Work, result => new WorkDone(result), start.TellFailure ? error => new WorkFailed(error.Message) : null);
        if (start.ThenFail)
        {
            throw new InvalidOperationException("Failed after starting work.");
        }
    }

    private void Handle(WorkDone done) => State = new WorkerState([.. State.Results, $"done {done.Result}"]);

    private void Handle(WorkFailed failed) => State = new WorkerState([.. State.Results, $"failed: {failed.Problem}"]);

    private void Handle(GetResults request) => request.ReplyTo.Reply(State.Results);
}
