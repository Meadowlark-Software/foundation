namespace Meadowlark.Foundation.Actors.Tests;

internal sealed partial class Worker : IActor<WorkerMessage>
{
    private readonly List<string> _results = [];

    private static void Handle(StartWork start, IActorContext<WorkerMessage> context) =>
        context.Run(start.Work, result => new WorkDone(result), start.TellFailure ? error => new WorkFailed(error.Message) : null);

    private void Handle(WorkDone done) => _results.Add($"done {done.Result}");

    private void Handle(WorkFailed failed) => _results.Add($"failed: {failed.Problem}");

    private IReadOnlyList<string> Handle(GetResults request) => [.. _results];
}
