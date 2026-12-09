using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// How the processes that share a key ring use it: under which application name, and how the keys are encrypted. The
/// processes that read the keys and the one that stores them are given the same.
/// </summary>
public sealed record SharedDataProtection
{
    /// <summary>The configuration section <see cref="FromConfiguration"/> reads.</summary>
    internal const string SectionName = "DataProtection";

    internal const string ProtectionKey = "Protection";
    internal const string ApplicationNameKey = "ApplicationName";
    internal const string CertificateWay = "Certificate";
    internal const string CertificatePathKey = "CertificatePath";
    internal const string CertificatePasswordKey = "CertificatePassword";
    internal const string PreviousCertificatesKey = "PreviousCertificates";
    internal const string PreviousPathKey = "Path";
    internal const string PreviousPasswordKey = "Password";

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
    /// <remarks>
    /// It runs as data protection is registered, while the host is built. Set in code, it should load nothing then, so a
    /// host built without the key material, such as in a test, still builds; <see cref="FromConfiguration"/> sets one that
    /// reads its settings only when the keys are first used.
    /// </remarks>
    public Action<IDataProtectionBuilder>? Protect { get; init; }

    /// <summary>
    /// Reads how the keys are shared from the <c>DataProtection</c> section: <c>Protection</c> names the way the keys are
    /// encrypted, and <c>ApplicationName</c>, if set, the <see cref="ApplicationName"/>. <c>Certificate</c> is built in,
    /// reading a PFX file from <c>CertificatePath</c> with the password <c>CertificatePassword</c>, if it has one;
    /// <paramref name="ways"/> adds others by name, such as <c>AzureKeyVault</c>. Names are matched ignoring case.
    /// </summary>
    /// <remarks>
    /// Outside development the keys must be encrypted, so a deployment that leaves <c>Protection</c> unset cannot use them
    /// rather than store or read them in the clear; in development, unset leaves them unencrypted. Every process that
    /// shares the keys, such as the API and the migration job that stores them, calls this with the same settings. A
    /// caller that names the application in code sets it on the result with <c>with</c>, and that wins.
    /// <para>
    /// The <c>Protection</c> settings are read, checked and acted on only when the keys are first used, such as when
    /// ASP.NET reads the key ring as the host starts, when a value is first protected, or when the migration job stores
    /// keys; never while the host is built, nor by a check of options on start. So any host builds without them, such as
    /// one a test builds to check its composition, or the build that writes an API's OpenAPI document, and settings added
    /// to the builder's configuration after this call are the ones used. Using the keys then throws
    /// <see cref="InvalidOperationException"/> when, outside development, <c>Protection</c> is unset; or it names no known
    /// way; or a setting the way needs is unset; or the way cannot load what it names, such as a PFX file that is missing
    /// or has no private key. The message names the setting, and the known ways.
    /// </para>
    /// <para>
    /// Every known way is registered, so keys encrypted one way stay readable after <c>Protection</c> names another, as
    /// long as the settings that way reads to decrypt them, such as <c>CertificatePath</c>, are still set.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="ways"/> names <c>Certificate</c>, or one name twice.</exception>
    public static SharedDataProtection FromConfiguration(
        IHostApplicationBuilder builder,
        IReadOnlyDictionary<string, KeyProtectionWay>? ways = null)
    {
        var known = Known(ways ?? new Dictionary<string, KeyProtectionWay>());
        var section = builder.Configuration.GetSection(SectionName);
        var applicationName = section[ApplicationNameKey] is { Length: > 0 } name ? name : null;
        return new SharedDataProtection
        {
            ApplicationName = applicationName,
            Protect = protection => ConfiguredKeyProtection.Register(protection, section, builder.Environment, known),
        };
    }

    private static Dictionary<string, KeyProtectionWay> Known(IReadOnlyDictionary<string, KeyProtectionWay> ways)
    {
        var known = new Dictionary<string, KeyProtectionWay>(StringComparer.OrdinalIgnoreCase)
        {
            [CertificateWay] = CertificateKeyProtection.Way,
        };
        foreach (var (name, way) in ways)
        {
            if (!known.TryAdd(name, way))
            {
                throw new ArgumentException(
                    $"The way {name} is given twice, or is the built-in {CertificateWay}; give each way once under its own name.",
                    nameof(ways));
            }
        }

        return known;
    }
}
