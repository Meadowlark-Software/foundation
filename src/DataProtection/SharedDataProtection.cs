using System.Security.Cryptography.X509Certificates;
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

    // CertificatePath names a PFX file, such as a mounted secret; CertificatePassword is its password, if it has one.
    private static readonly KeyProtectionWay Certificate = new()
    {
        RequiredSettings = [CertificatePathKey],
        Protect = (protection, section) => protection.ProtectKeysWithCertificate(
            // The path is set: FromConfiguration checks every required setting before it calls Protect.
            X509CertificateLoader.LoadPkcs12FromFile(section[CertificatePathKey]!, section[CertificatePasswordKey])),
    };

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

    /// <summary>
    /// Reads how the keys are shared from the <c>DataProtection</c> section: <c>Protection</c> names the way the keys are
    /// encrypted, and <c>ApplicationName</c>, if set, the <see cref="ApplicationName"/>. <c>Certificate</c> is built in,
    /// reading a PFX file from <c>CertificatePath</c> with the password <c>CertificatePassword</c>, if it has one;
    /// <paramref name="ways"/> adds others by name, such as <c>AzureKeyVault</c>. Names are matched ignoring case.
    /// </summary>
    /// <remarks>
    /// Outside development the keys must be encrypted, so a deployment that leaves <c>Protection</c> unset refuses to
    /// start rather than store them in the clear; in development, unset leaves them unencrypted. Every process that shares
    /// the keys, such as the API and the migration job that stores them, calls this with the same settings. A caller that
    /// names the application in code sets it on the result with <c>with</c>, and that wins.
    /// <para>
    /// The <c>Protection</c> settings are checked, and a way's own read, only when <see cref="Protect"/> runs, which
    /// registering data protection with the result does as the host is built, so a host that never registers it, such as
    /// the build that writes an API's OpenAPI document with its keys in memory, needs none of them. <see cref="Protect"/>
    /// then throws <see cref="InvalidOperationException"/> when, outside development, <c>Protection</c> is unset; or it
    /// names no known way; or a setting the way needs is unset. The message names the setting, and the known ways.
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
            Protect = protection => Chosen(builder, section, known)?.Invoke(protection),
        };
    }

    private static Dictionary<string, KeyProtectionWay> Known(IReadOnlyDictionary<string, KeyProtectionWay> ways)
    {
        var known = new Dictionary<string, KeyProtectionWay>(StringComparer.OrdinalIgnoreCase) { [CertificateWay] = Certificate };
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

    private static Action<IDataProtectionBuilder>? Chosen(
        IHostApplicationBuilder builder,
        IConfigurationSection section,
        Dictionary<string, KeyProtectionWay> known)
    {
        var name = section[ProtectionKey];
        if (string.IsNullOrEmpty(name))
        {
            return builder.Environment.IsDevelopment()
                ? null
                : throw new InvalidOperationException(
                    $"{SectionName}:{ProtectionKey} is not set; outside development the data protection keys must be encrypted. Set it to one of: {string.Join(", ", known.Keys)}.");
        }

        if (!known.TryGetValue(name, out var way))
        {
            throw new InvalidOperationException(
                $"{SectionName}:{ProtectionKey} is {name}, which is none of: {string.Join(", ", known.Keys)}.");
        }

        foreach (var setting in way.RequiredSettings)
        {
            if (string.IsNullOrEmpty(section[setting]))
            {
                throw new InvalidOperationException(
                    $"{SectionName}:{setting} is not set, and {SectionName}:{ProtectionKey} {name} needs it.");
            }
        }

        return protection => way.Protect(protection, section);
    }
}
