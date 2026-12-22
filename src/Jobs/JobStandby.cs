namespace Meadowlark.Foundation.Jobs;

/// <summary>Specifies why a process is not running an enabled job.</summary>
internal enum JobStandby
{
    /// <summary>This process holds the job, or has not tried to take it yet.</summary>
    None,

    /// <summary>Another process holds the job.</summary>
    HeldElsewhere,

    /// <summary>The lock could not be reached, so it is possible that no process holds the job.</summary>
    LockUnreachable,
}
