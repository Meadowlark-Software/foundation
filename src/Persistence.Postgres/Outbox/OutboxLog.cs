using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>The messages the outbox's delivery job logs.</summary>
/// <remarks>Static because the generated logging methods are, and apart from the generic job so they are generated once.</remarks>
internal static partial class OutboxLog
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Delivering outbox event {Id} ({Type}) failed on attempt {Attempt}; it will be tried again at {NextAttempt}")]
    public static partial void DeliveryFailed(ILogger logger, Exception exception, long id, string type, int attempt, DateTimeOffset nextAttempt);
}
