namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents a read-only view of what the job hosts recorded.</summary>
internal sealed class RecordedJobBoard : IJobBoard
{
    private readonly IJobRecorder _recorder;

    public RecordedJobBoard(IJobRecorder recorder)
    {
        _recorder = recorder;
    }

    public IReadOnlyList<JobStatus> Snapshot() => _recorder.Snapshot();
}
