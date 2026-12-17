using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>Represents an encryptor of new keys that uses the encryptor of the way <c>DataProtection:Protection</c> names.</summary>
/// <remarks>
/// The encryptor is created on first use, or by the start check, by running the way's key management configuration on
/// separate options.
/// </remarks>
internal sealed class ChosenWayEncryptor : IXmlEncryptor
{
    private readonly Lazy<IXmlEncryptor> _encryptor;

    public ChosenWayEncryptor(KeyProtectionCheck check, IConfigurationSection section, IReadOnlyList<WayEncryption> ways, IServiceProvider services)
    {
        // A failed attempt is not kept, so a secret that becomes readable later is used then.
        _encryptor = new Lazy<IXmlEncryptor>(() => Make(check, section, ways, services), LazyThreadSafetyMode.PublicationOnly);
    }

    public EncryptedXmlInfo Encrypt(XElement plaintextElement) => _encryptor.Value.Encrypt(plaintextElement);

    /// <summary>Creates the chosen way's encryptor immediately, so unusable settings fail here, naming the setting.</summary>
    /// <exception cref="InvalidOperationException">The settings are not usable.</exception>
    public void Prepare() => _ = _encryptor.Value;

    private static IXmlEncryptor Make(KeyProtectionCheck check, IConfigurationSection section, IReadOnlyList<WayEncryption> ways, IServiceProvider services)
    {
        var chosen = check.Chosen()
            ?? throw new InvalidOperationException("No way was chosen to encrypt the keys, so none should have been asked to encrypt one.");
        var options = new KeyManagementOptions();
        foreach (var way in ways.Where(way => string.Equals(way.Way, chosen, StringComparison.OrdinalIgnoreCase)))
        {
            var configuration = (IConfigureOptions<KeyManagementOptions>)(way.Configuration.ImplementationInstance
                ?? way.Configuration.ImplementationFactory?.Invoke(services)
                ?? ActivatorUtilities.CreateInstance(
                    services,
                    // A descriptor that is not keyed has an instance, a factory or a type.
                    way.Configuration.ImplementationType!));
            configuration.Configure(options);
        }

        return options.XmlEncryptor
            ?? throw new InvalidOperationException(
                $"{SharedDataProtection.SectionName}:{SharedDataProtection.ProtectionKey} is {section[SharedDataProtection.ProtectionKey]}, whose way registered no encryptor of new keys.");
    }
}
