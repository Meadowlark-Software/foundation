using Microsoft.AspNetCore.DataProtection;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// How the processes that share a key ring use it: under which application name, and how the keys are encrypted. The
/// processes that read the keys and the one that stores them are given the same.
/// </summary>
public sealed record SharedDataProtection
{
    /// <summary>
    /// The name under which values are protected, which every process that reads another's values must share, such as an
    /// API and the worker that reads the tokens it stored. Unset, it is the host's application name, which differs from
    /// one host project to the next.
    /// </summary>
    public string? ApplicationName { get; init; }

    /// <summary>
    /// Encrypts each key before it is stored, and decrypts it when read, such as with
    /// <c>ProtectKeysWithAzureKeyVault</c> or <c>ProtectKeysWithCertificate</c>. Unset, the keys are stored as ASP.NET
    /// writes them, unencrypted, so whoever can read the store can forge or read what they protect.
    /// </summary>
    public Action<IDataProtectionBuilder>? Protect { get; init; }
}
