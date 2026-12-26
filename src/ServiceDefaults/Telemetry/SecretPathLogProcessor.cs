using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Meadowlark.Foundation.ServiceDefaults.Telemetry;

/// <summary>Provides a processor that hides <see cref="SecretPaths"/> in each log record's message and values.</summary>
internal sealed class SecretPathLogProcessor : BaseProcessor<LogRecord>
{
    private readonly SecretPaths _paths;

    public SecretPathLogProcessor(SecretPaths paths)
    {
        _paths = paths;
    }

    public override void OnEnd(LogRecord data)
    {
        data.Body = data.Body is { } body ? _paths.Hide(body) : null;
        data.FormattedMessage = data.FormattedMessage is { } message ? _paths.Hide(message) : null;
        data.Attributes = data.Attributes is { } values ? _paths.HideIn(values) : null;
    }
}
