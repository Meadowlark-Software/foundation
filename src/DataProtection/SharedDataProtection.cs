using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Represents how the processes that share a key ring use it: the application name and how the keys are encrypted.
/// </summary>
/// <remarks>Give the processes that read the keys and the process that stores them the same value.</remarks>
public sealed record SharedDataProtection
{
    /// <summary>Represents the configuration section <see cref="FromConfiguration"/> reads.</summary>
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
    /// Gets the application name under which values are protected. The default is <see langword="null"/>, which uses the
    /// host's application name.
    /// </summary>
    /// <remarks>
    /// Every process that reads another's values, such as an API and a worker that reads the tokens it stored, must use
    /// the same name. The host's application name differs between host projects.
    /// </remarks>
    public string? ApplicationName { get; init; }

    /// <summary>
    /// Gets the action that configures how each key is encrypted when stored and decrypted when read, such as with
    /// <c>ProtectKeysWithAzureKeyVault</c> or <c>ProtectKeysWithCertificate</c>. The default is <see langword="null"/>,
    /// which stores the keys unencrypted.
    /// </summary>
    /// <remarks>
    /// Unencrypted keys let anyone who can read the store forge or read the values they protect. The action runs while
    /// the host is built, so it should load nothing then. Otherwise, the host cannot be built without the key material,
    /// such as in a test. <see cref="FromConfiguration"/> sets an action that reads its settings only when the keys are
    /// first used.
    /// </remarks>
    public Action<IDataProtectionBuilder>? Protect { get; init; }

    /// <summary>
    /// Creates a <see cref="SharedDataProtection"/> from the <c>DataProtection</c> configuration section.
    /// </summary>
    /// <param name="builder">The host builder whose configuration and environment are read.</param>
    /// <param name="ways">
    /// The ways of encrypting the keys, besides the built-in <c>Certificate</c>, by the name <c>Protection</c> uses, such as
    /// <c>AzureKeyVault</c>; or <see langword="null"/> for none.
    /// </param>
    /// <returns>The data protection settings the section describes.</returns>
    /// <exception cref="ArgumentException"><paramref name="ways"/> names <c>Certificate</c>, or one name twice, ignoring case.</exception>
    /// <remarks>
    /// <para>
    /// <c>Protection</c> names the way the keys are encrypted, ignoring case, and <c>ApplicationName</c>, if set, is the
    /// <see cref="ApplicationName"/>. <c>Certificate</c> reads a PFX file from <c>CertificatePath</c> with the optional
    /// password <c>CertificatePassword</c>. To set the application name in code, use <c>with</c> on the result.
    /// </para>
    /// <para>
    /// Outside development, <c>Protection</c> must be set; in development, leaving it unset stores the keys unencrypted.
    /// Every process that shares the keys, such as an API and the migration job that stores them, must use the same
    /// settings.
    /// </para>
    /// <para>
    /// The <c>Protection</c> settings are read and validated only when the keys are first used, such as when the host
    /// starts, a value is first protected, or the key stock is filled. They are never read while the host is built or
    /// options are validated on start, so a host builds without them, such as in a test or the build that writes an API's
    /// OpenAPI document. Settings added to the configuration after this call are used.
    /// </para>
    /// <para>
    /// Using the keys throws <see cref="InvalidOperationException"/>, naming the setting, if <c>Protection</c> is unset
    /// outside development or names no known way, or if its way lacks a required setting or cannot load what it names,
    /// such as a PFX file that is missing or has no private key. When a value is being protected, ASP.NET wraps that
    /// exception in a <see cref="System.Security.Cryptography.CryptographicException"/>. A process that starts its host
    /// without the key material must not register data protection from this configuration. A certificate that fails to
    /// load is loaded again on its next use.
    /// </para>
    /// <para>
    /// To rotate the certificate, set the new one in <c>CertificatePath</c> and keep the old one in
    /// <c>PreviousCertificates:0:Path</c> and <c>PreviousCertificates:0:Password</c>, such as
    /// <c>DataProtection__PreviousCertificates__0__Path</c>, until every key it encrypted has expired. That takes up to 15
    /// months with ASP.NET's default key lifetime of 90 days, because the stock reaches at least a year ahead. Previous
    /// certificates only decrypt. Without the old one, the keys it encrypted, and the values they protected, are
    /// unreadable.
    /// </para>
    /// <para>
    /// Every known way is registered, so keys encrypted one way stay readable after <c>Protection</c> names another, as
    /// long as the settings that way decrypts with, such as <c>CertificatePath</c>, are still set.
    /// </para>
    /// </remarks>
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
                    $"The way '{name}' is given twice or is the built-in {CertificateWay} way. Give each way a unique name, ignoring case.",
                    nameof(ways));
            }
        }

        return known;
    }
}
