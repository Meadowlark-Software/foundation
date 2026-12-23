using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Provides validation of the <c>DataProtection</c> section. <c>Protection</c> must be set outside development, and must
/// name a known way whose required settings are all set.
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

    private string Names() => string.Join(", ", _known.Keys);
}
