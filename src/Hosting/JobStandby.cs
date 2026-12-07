namespace Meadowlark.Foundation.Hosting;

/// <summary>Why a process is not running a job it would run, as its board shows it.</summary>
internal enum JobStandby
{
    /// <summary>It holds the job, or has not asked for it yet.</summary>
    None,

    /// <summary>Another process holds the job.</summary>
    HeldElsewhere,

    /// <summary>The lock could not be asked, so no process may hold the job.</summary>
    LockUnreachable,
}
