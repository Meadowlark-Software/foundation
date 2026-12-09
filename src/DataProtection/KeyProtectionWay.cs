using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// One way of encrypting the data protection keys that <c>DataProtection:Protection</c> can name, given to
/// <see cref="SharedDataProtection.FromConfiguration"/> beside the built-in <c>Certificate</c>, such as
/// <c>AzureKeyVault</c> from <c>Meadowlark.Foundation.DataProtection.Azure</c>, whose dependencies this package does not
/// take.
/// </summary>
public sealed record KeyProtectionWay
{
    /// <summary>
    /// The settings of the <c>DataProtection</c> section this way cannot do without, such as <c>KeyVaultKeyId</c>. When
    /// the keys are first used and <c>DataProtection:Protection</c> names this way, each must be set and not empty, or
    /// using the keys throws naming it, before anything <see cref="Register"/> registered to encrypt them runs. Empty, the
    /// way needs none.
    /// </summary>
    public IReadOnlyList<string> RequiredSettings { get; init; } = [];

    /// <summary>
    /// Registers how this way encrypts new keys and decrypts the keys it encrypted, given the <c>DataProtection</c>
    /// section. It runs as data protection is registered, while the host is built and before any setting is checked, so it
    /// reads no setting and loads nothing then: it registers factories that read the section when they are first
    /// resolved, such as <c>ProtectKeysWithAzureKeyVault</c>'s overloads that take a <c>Func&lt;IServiceProvider, ...&gt;</c>.
    /// </summary>
    /// <remarks>
    /// Every way given is registered, whichever <c>DataProtection:Protection</c> names, so keys one way encrypted stay
    /// readable after a deployment moves to another. What it registers as an <see cref="IConfigureOptions{TOptions}"/> of
    /// <see cref="KeyManagementOptions"/>, which is how ASP.NET sets the encryptor of new keys, runs only when
    /// <c>DataProtection:Protection</c> names this way, after <see cref="RequiredSettings"/> are checked; the rest runs
    /// whenever it is resolved.
    /// </remarks>
    public required Action<IDataProtectionBuilder, IConfigurationSection> Register { get; init; }
}
