using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Hosting.Jobs;

/// <summary>The messages a <see cref="JobHost{TJob}"/> logs.</summary>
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
}
