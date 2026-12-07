using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Keeps a year of keys stored ahead, each taking over two days before the one before it expires, so the processes,
/// which make no keys of their own, go on rotating them between runs.
/// </summary>
/// <remarks>
/// A process whose only keys have expired cannot protect anything new, though it still reads what they protected, so the
/// stock must outlast the longest time between two runs. Copied elements keep their encryption: they are stored as they
/// were, and read with the same <see cref="SharedDataProtection.Protect"/>.
/// </remarks>
internal sealed partial class YearAheadKeyStock : IDataProtectionKeyStock
{
    /// <summary>How far ahead the stored keys reach once the stock is filled.</summary>
    public static readonly TimeSpan Ahead = TimeSpan.FromDays(365);

    /// <summary>
    /// How long before a key expires the next one takes over, so a process that read the keys a day ago already holds it.
    /// </summary>
    public static readonly TimeSpan Overlap = TimeSpan.FromDays(2);

    private readonly IKeyManager _keys;
    private readonly IOptions<KeyManagementOptions> _options;
    private readonly IReadOnlyList<KeyImport> _imports;
    private readonly TimeProvider _time;
    private readonly ILogger<YearAheadKeyStock> _logger;

    public YearAheadKeyStock(
        IKeyManager keys,
        IOptions<KeyManagementOptions> options,
        IEnumerable<KeyImport> imports,
        TimeProvider time,
        ILogger<YearAheadKeyStock> logger)
    {
        _keys = keys;
        _options = options;
        _imports = [.. imports];
        _time = time;
        _logger = logger;
    }

    public void Fill()
    {
        foreach (var import in _imports)
        {
            Copy(import.Source);
        }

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

    // Every element, a revocation as much as a key, so a key revoked in the old store stays revoked in the new one.
    private void Copy(IXmlRepository source)
    {
        var target = _options.Value.XmlRepository
            ?? throw new InvalidOperationException("No key store is set to copy the keys into.");
        var held = target.GetAllElements().Select(Text).ToHashSet(StringComparer.Ordinal);
        var copied = 0;
        foreach (var element in source.GetAllElements())
        {
            if (held.Add(Text(element)))
            {
                target.StoreElement(element, FriendlyName(element));
                copied++;
            }
        }

        LogCopied(_logger, copied);
    }

    private static string Text(XElement element) => element.ToString(SaveOptions.DisableFormatting);

    // As ASP.NET names them: key- and the key's ID; a revocation has no name of its own.
    private static string FriendlyName(XElement element) =>
        element.Attribute("id")?.Value is { } id ? $"key-{id}" : element.Name.LocalName;

    [LoggerMessage(Level = LogLevel.Information, Message = "Copied {Copied} data protection elements from the store the keys were kept in before")]
    private static partial void LogCopied(ILogger logger, int copied);

    [LoggerMessage(Level = LogLevel.Information, Message = "Stored {Made} new data protection keys; the keys reach to {End:u}")]
    private static partial void LogStocked(ILogger logger, int made, DateTimeOffset end);
}
