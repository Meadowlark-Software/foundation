namespace Meadowlark.Foundation.Hosting;

/// <summary>The schedule one job type was registered with, for its host.</summary>
internal sealed record JobRegistration<TJob>(JobSchedule Schedule)
    where TJob : IScheduledJob;
