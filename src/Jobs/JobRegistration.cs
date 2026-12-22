namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents the schedule a job type is registered with.</summary>
// No member uses TJob. It makes each job's registration a separate service type, so the container gives a job's host and
// runner that job's schedule.
// ReSharper disable once UnusedTypeParameter
internal sealed record JobRegistration<TJob>(JobSchedule Schedule)
    where TJob : IScheduledJob;
