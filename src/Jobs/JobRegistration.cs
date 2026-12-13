namespace Meadowlark.Foundation.Jobs;

/// <summary>The schedule one job type was registered with, for its host.</summary>
// No member uses TJob: it makes each job's registration a service type of its own, so the container gives a job's host
// and runner that job's schedule and not another's.
// ReSharper disable once UnusedTypeParameter
internal sealed record JobRegistration<TJob>(JobSchedule Schedule)
    where TJob : IScheduledJob;
