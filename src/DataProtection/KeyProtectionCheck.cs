using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Provides validation of the <c>DataProtection</c> section. <c>Protection</c> must be set outside development, and must
/// name a known way whose required settings are all set. The section must hold no key that nothing reads.
/// </summary>
internal sealed class KeyProtectionCheck
{
    private const string Section = SharedDataProtection.SectionName;
    private const string Protection = SharedDataProtection.ProtectionKey;

    private readonly IConfigurationSection _section;
    private readonly IHostEnvironment _environment;
    private readonly IReadOnlyDictionary<string, KeyProtectionWay> _known;

    public KeyProtectionCheck(IConfigurationSection section, IHostEnvironment environment, IReadOnlyDictionary<string, KeyProtectionWay> known)
    {
        _section = section;
        _environment = environment;
        _known = known;
    }

    /// <summary>Gets a value indicating whether the keys are left unencrypted: in development, with <c>Protection</c> unset.</summary>
    public bool Unencrypted => _environment.IsDevelopment() && string.IsNullOrEmpty(_section[Protection]);

    /// <summary>Returns the way <c>Protection</c> names, or <see langword="null"/> if the keys are left unencrypted.</summary>
    /// <exception cref="InvalidOperationException">The settings are not usable; the message names the setting.</exception>
    public string? Chosen()
    {
        RefuseUnreadKeys();
        var name = _section[Protection];
        if (string.IsNullOrEmpty(name))
        {
            return _environment.IsDevelopment()
                ? null
                : throw new InvalidOperationException(
                    $"{Section}:{Protection} is not set, but outside development the data protection keys must be encrypted. Set it to one of: {Names()}.");
        }

        if (!_known.TryGetValue(name, out var way))
        {
            throw new InvalidOperationException($"{Section}:{Protection} is '{name}', which is not a known way. Set it to one of: {Names()}.");
        }

        foreach (var setting in way.RequiredSettings)
        {
            if (string.IsNullOrEmpty(_section[setting]))
            {
                throw new InvalidOperationException($"{Section}:{setting} is not set, but {Section}:{Protection} '{name}' requires it.");
            }
        }

        return name;
    }

    // A misspelled PreviousCertificates was once ignored, which left the keys that the old certificate encrypted unreadable.
    private void RefuseUnreadKeys()
    {
        var ways = _known.Values.SelectMany(way => way.RequiredSettings.Concat(way.OptionalSettings));
        string[] read = [Protection, SharedDataProtection.ApplicationNameKey, .. ways];
        var previous = _section.GetSection(SharedDataProtection.PreviousCertificatesKey);
        if (!string.IsNullOrEmpty(previous.Value))
        {
            throw new InvalidOperationException(
                $"{previous.Path} is a single value. Set the path of each previous certificate, such as {previous.Path}:0:{SharedDataProtection.PreviousPathKey}.");
        }

        var unread = Unread(_section, read)
            .Concat(previous.GetChildren().SelectMany(certificate =>
                Unread(certificate, [SharedDataProtection.PreviousPathKey, SharedDataProtection.PreviousPasswordKey])))
            .ToList();
        if (unread.Count > 0)
        {
            throw new InvalidOperationException($"Nothing reads {string.Join(" or ", unread)}. Correct the name, or remove the setting.");
        }
    }

    private static IEnumerable<string> Unread(IConfigurationSection section, string[] read) =>
        section.GetChildren().Where(child => !read.Contains(child.Key, StringComparer.OrdinalIgnoreCase)).Select(child => child.Path);

    private string Names() => string.Join(", ", _known.Keys);
}
