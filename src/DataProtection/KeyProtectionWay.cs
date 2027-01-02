using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Represents a way of encrypting the data protection keys that <c>DataProtection:Protection</c> can name, such as one that
/// wraps each key with a key in a vault.
/// </summary>
/// <remarks>
/// Pass ways to <see cref="SharedDataProtection.FromConfiguration"/>; <c>Certificate</c> is built in.
/// </remarks>
public sealed record KeyProtectionWay
{
    /// <summary>
    /// Gets the <c>DataProtection</c> settings this way requires, such as <c>KeyId</c>. The default is empty.
    /// </summary>
    /// <remarks>
    /// When <c>DataProtection:Protection</c> names this way, the first use of the keys throws, naming the setting, if any
    /// of these is unset or empty. The check runs before anything <see cref="Register"/> registered to encrypt keys.
    /// </remarks>
    public IReadOnlyList<string> RequiredSettings { get; init; } = [];

    /// <summary>
    /// Gets the other <c>DataProtection</c> settings this way reads, such as <c>TenantId</c>. The default is empty.
    /// </summary>
    /// <remarks>
    /// The first use of the keys throws if the section holds a key that is in neither list of any way and that the package
    /// does not read, whichever way <c>DataProtection:Protection</c> names.
    /// </remarks>
    public IReadOnlyList<string> OptionalSettings { get; init; } = [];

    /// <summary>
    /// Gets the action that registers how this way encrypts new keys and decrypts the keys it encrypted, given the
    /// <c>DataProtection</c> section.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The action runs while the host is built, before any setting is checked, so it must not read settings or load
    /// anything. Register factories that read the section when first resolved instead.
    /// </para>
    /// <para>
    /// Every way is registered, whichever <c>DataProtection:Protection</c> names, so keys one way encrypted stay readable
    /// after a deployment moves to another. An <see cref="IConfigureOptions{TOptions}"/> of
    /// <see cref="KeyManagementOptions"/> it registers, which sets the encryptor of new keys, runs only when
    /// <c>DataProtection:Protection</c> names this way, after <see cref="RequiredSettings"/> are checked.
    /// </para>
    /// </remarks>
    public required Action<IDataProtectionBuilder, IConfigurationSection> Register { get; init; }
}
