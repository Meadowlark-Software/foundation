using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Hosting;

/// <summary>The messages a <see cref="JobHost{TJob}"/> and its <see cref="JobRunner{TJob}"/> log.</summary>
/// <remarks>Static because the generated logging methods are, and apart from the generic host so they are generated once.</remarks>
internal static partial class JobHostLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "The {Job} job is switched off")]
    public static partial void SwitchedOff(ILogger logger, string job);

    [LoggerMessage(Level = LogLevel.Information, Message = "The {Job} job is switched off by the Jobs settings")]
    public static partial void SwitchedOffBySettings(ILogger logger, string job);

    [LoggerMessage(Level = LogLevel.Error, Message = "A pass of the {Job} job failed; it will try again")]
    public static partial void PassFailed(ILogger logger, Exception exception, string job);

    [LoggerMessage(Level = LogLevel.Error, Message = "The {Step} step of the {Job} job failed")]
    public static partial void StepFailed(ILogger logger, Exception exception, string step, string job);

    [LoggerMessage(Level = LogLevel.Information, Message = "Another process runs the {Job} job; this one stands by")]
    public static partial void HeldElsewhere(ILogger logger, string job);

    [LoggerMessage(Level = LogLevel.Information, Message = "This process now runs the {Job} job")]
    public static partial void TookOver(ILogger logger, string job);

    [LoggerMessage(Level = LogLevel.Warning, Message = "This process lost its hold on the {Job} job and stands by")]
    public static partial void Lost(ILogger logger, string job);

    [LoggerMessage(Level = LogLevel.Error, Message = "The lock for the {Job} job failed")]
    public static partial void LockFailed(ILogger logger, Exception exception, string job);
}
