using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Has the key store check the settings before the key ring is read or written, and new keys encrypted the way the
/// settings choose, without reading either as the options are made.
/// </summary>
internal sealed class KeyProtectionOptions : IPostConfigureOptions<KeyManagementOptions>
{
    private readonly KeyProtectionCheck _check;
    private readonly ChosenWayEncryptor _encryptor;

    public KeyProtectionOptions(KeyProtectionCheck check, ChosenWayEncryptor encryptor)
    {
        _check = check;
        _encryptor = encryptor;
    }

    public void PostConfigure(string? name, KeyManagementOptions options)
    {
        if (name != Options.DefaultName)
        {
            return;
        }

        // Without a store, ASP.NET picks its own, with its own encryption, as it does without this package.
        if (options.XmlRepository is { } store)
        {
            options.XmlRepository = new CheckedXmlRepository(store, _check);
        }

        // Unencrypted, ASP.NET stores the keys as they are only when no encryptor is set at all.
        if (!_check.Unencrypted)
        {
            options.XmlEncryptor = _encryptor;
        }
    }
}
