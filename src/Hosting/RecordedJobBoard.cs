namespace Meadowlark.Foundation.Hosting;

/// <summary>Reads the board from what the job hosts recorded, so a reader cannot write to it.</summary>
internal sealed class RecordedJobBoard : IJobBoard
{
    private readonly IJobRecorder _recorder;

    public RecordedJobBoard(IJobRecorder recorder)
    {
        _recorder = recorder;
    }

    public IReadOnlyList<JobStatus> Snapshot() => _recorder.Snapshot();
}
