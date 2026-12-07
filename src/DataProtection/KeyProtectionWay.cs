using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// One way of encrypting the data protection keys that <c>DataProtection:Protection</c> can name, given to
/// <see cref="SharedDataProtection.FromConfiguration"/> beside the built-in <c>Certificate</c>, such as
/// <c>AzureKeyVault</c>, whose package this one does not take.
/// </summary>
public sealed record KeyProtectionWay
{
    /// <summary>
    /// The settings of the <c>DataProtection</c> section this way cannot do without, such as <c>KeyId</c>. Each must be
    /// set and not empty, or <see cref="SharedDataProtection.FromConfiguration"/> throws naming it, before
    /// <see cref="Protect"/> is called. Empty, the way needs none.
    /// </summary>
    public IReadOnlyList<string> RequiredSettings { get; init; } = [];

    /// <summary>
    /// Encrypts the keys with the settings of the <c>DataProtection</c> section, such as by calling
    /// <c>ProtectKeysWithAzureKeyVault</c>. Every setting of <see cref="RequiredSettings"/> is set when it is called.
    /// </summary>
    public required Action<IDataProtectionBuilder, IConfigurationSection> Protect { get; init; }
}
