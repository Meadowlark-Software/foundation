using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Persistence.Postgres.DataProtection;

/// <summary>
/// Keeps a year of data protection keys stored ahead, each taking over two days before the one before it expires, so the
/// services, which may only read the keys, go on rotating them between deploys. The migration job runs it.
/// </summary>
/// <remarks>
/// A service whose only keys have expired cannot protect anything, since it makes no keys of its own, so the stock must
/// outlast the longest time between two runs of the job.
/// </remarks>
internal sealed partial class DataProtectionKeyStock
{
    /// <summary>How far ahead the stored keys reach once the job has run.</summary>
    public static readonly TimeSpan Ahead = TimeSpan.FromDays(365);

    /// <summary>
    /// How long before a key expires the next one takes over, so a process that read the keys a day ago already holds it.
    /// </summary>
    public static readonly TimeSpan Overlap = TimeSpan.FromDays(2);

    private readonly IKeyManager _keys;
    private readonly IOptions<KeyManagementOptions> _options;
    private readonly TimeProvider _time;
    private readonly ILogger<DataProtectionKeyStock> _logger;

    public DataProtectionKeyStock(
        IKeyManager keys,
        IOptions<KeyManagementOptions> options,
        TimeProvider time,
        ILogger<DataProtectionKeyStock> logger)
    {
        _keys = keys;
        _options = options;
        _time = time;
        _logger = logger;
    }

    public void Fill()
    {
        var now = _time.GetUtcNow();
        var lifetime = _options.Value.NewKeyLifetime;
        var usable = _keys.GetAllKeys().Where(key => !key.IsRevoked && key.ExpirationDate > now).ToList();
        var made = 0;

        // With no usable key, one is made to start now; a revoked or expired key protects nothing new.
        var end = usable.Count > 0 ? usable.Max(key => key.ExpirationDate) : now;
        while (end < now + Ahead)
        {
            var activation = end - Overlap > now ? end - Overlap : now;
            _keys.CreateNewKey(activation, activation + lifetime);
            end = activation + lifetime;
            made++;
        }

        LogStocked(_logger, made, end);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Stored {Made} new data protection keys; the keys reach to {End:u}")]
    private static partial void LogStocked(ILogger logger, int made, DateTimeOffset end);
}
