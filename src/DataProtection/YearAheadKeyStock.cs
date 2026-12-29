using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Represents a key stock that stores a year of keys ahead, each activated two days before the previous one expires, so
/// processes that create no keys keep rotating them between runs.
/// </summary>
/// <remarks>
/// A process whose keys have all expired cannot protect new values, though it can still read old ones, so the stock must
/// outlast the longest time between runs. Copied elements are stored unchanged and read with the same
/// <see cref="SharedDataProtection.Protect"/>. A key that cannot be decrypted has valid dates but protects nothing, so
/// only the keys that can be decrypted count toward the year.
/// </remarks>
internal sealed partial class YearAheadKeyStock : IDataProtectionKeyStock
{
    /// <summary>Represents how far ahead the stored keys reach once the stock is filled.</summary>
    public static readonly TimeSpan Ahead = TimeSpan.FromDays(365);

    /// <summary>
    /// Represents how long before a key expires the next one is activated, so a process that read the keys a day ago
    /// already has it.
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
        var usable = Readable([.. _keys.GetAllKeys().Where(key => !key.IsRevoked && key.ExpirationDate > now)], now);
        var made = 0;

        // With no usable key active, the first new key is activated now. A revoked or expired key protects nothing new.
        var end = usable.Exists(key => key.ActivationDate <= now) ? usable.Max(key => key.ExpirationDate) : now;
        while (end < now + Ahead)
        {
            var activation = end - Overlap > now ? end - Overlap : now;
            _keys.CreateNewKey(activation, activation + lifetime);
            end = activation + lifetime;
            made++;
        }

        LogStocked(_logger, made, end);
    }

    // Storing a new key in place of an active one that these settings cannot read would hide a wrong certificate, and sign
    // everyone out.
    private List<IKey> Readable(List<IKey> current, DateTimeOffset now)
    {
        var readable = new List<IKey>();
        Exception? failure = null;
        foreach (var key in current)
        {
            if (WhyUnreadable(key) is { } reason)
            {
                failure ??= reason;
            }
            else
            {
                readable.Add(key);
            }
        }

        if (failure is null)
        {
            return readable;
        }

        var unreadable = current.Count - readable.Count;
        if (!readable.Exists(key => key.ActivationDate <= now))
        {
            throw new InvalidOperationException(
                "No active data protection key in the store can be decrypted with this process's settings: "
                + $"{unreadable} of the {current.Count} unexpired keys cannot be. "
                + "To keep the values they protected, restore the certificate or vault key that encrypted them. "
                + "To start with new keys, delete the ones that cannot be decrypted from the store, which leaves those values unreadable.",
                failure);
        }

        LogUnreadable(_logger, unreadable, failure);

        return readable;
    }

    // ASP.NET decrypts a key only when its encryptor is first created.
    private static Exception? WhyUnreadable(IKey key)
    {
        try
        {
            return key.CreateEncryptor() is null ? new NotSupportedException($"No encryptor supports the data protection key {key.KeyId}.") : null;
        }
#pragma warning disable CA1031 // Each way of encrypting keys fails with its own exceptions, and every one of them means the key cannot be read now.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            return exception;
        }
    }

    // Copies revocations as well as keys, so a key revoked in the old store stays revoked in the new one.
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

    // ASP.NET names a key element key- and its ID. A revocation has no ID attribute, so its element name is used.
    private static string FriendlyName(XElement element) =>
        element.Attribute("id")?.Value is { } id ? $"key-{id}" : element.Name.LocalName;

    [LoggerMessage(Level = LogLevel.Information, Message = "Copied {Copied} data protection elements from the previous store.")]
    private static partial void LogCopied(ILogger logger, int copied);

    [LoggerMessage(Level = LogLevel.Information, Message = "Stored {Made} new data protection keys; the last key expires at {End:u}.")]
    private static partial void LogStocked(ILogger logger, int made, DateTimeOffset end);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Unreadable} unexpired data protection keys cannot be decrypted, so what they protected is unreadable.")]
    private static partial void LogUnreadable(ILogger logger, int unreadable, Exception exception);
}
