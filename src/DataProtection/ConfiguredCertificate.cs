using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// The certificates the <c>DataProtection</c> section names, each with its private key, which decrypting the keys needs:
/// <c>CertificatePath</c>, which encrypts new keys, and <c>PreviousCertificates</c>, each a <c>Path</c> and a
/// <c>Password</c>, kept after a rotation only to decrypt the keys they encrypted. Loaded the first time they are asked
/// for.
/// </summary>
/// <remarks>
/// A failed load is not kept: the next use loads again, so a secret mounted a moment late does not fail the process for
/// good.
/// </remarks>
internal sealed class ConfiguredCertificate : IDisposable
{
    private const string Section = SharedDataProtection.SectionName;

    private readonly Lazy<X509Certificate2?> _current;
    private readonly Lazy<IReadOnlyList<X509Certificate2>> _previous;

    public ConfiguredCertificate(IConfigurationSection section)
    {
        _current = new Lazy<X509Certificate2?>(() => LoadCurrent(section), LazyThreadSafetyMode.PublicationOnly);
        _previous = new Lazy<IReadOnlyList<X509Certificate2>>(() => LoadPrevious(section), LazyThreadSafetyMode.PublicationOnly);
    }

    /// <summary>The certificate that encrypts new keys, or null when no path is set.</summary>
    /// <exception cref="InvalidOperationException">The file cannot be read as a PFX file, or has no private key.</exception>
    public X509Certificate2? Current => _current.Value;

    /// <summary>Every certificate that may have encrypted a stored key: the current one, if set, and the previous ones.</summary>
    /// <exception cref="InvalidOperationException">A file cannot be read as a PFX file, or has no private key.</exception>
    public IReadOnlyList<X509Certificate2> All => Current is { } current ? [current, .. _previous.Value] : _previous.Value;

    public void Dispose()
    {
        if (_current.IsValueCreated)
        {
            _current.Value?.Dispose();
        }

        if (_previous.IsValueCreated)
        {
            foreach (var certificate in _previous.Value)
            {
                certificate.Dispose();
            }
        }
    }

    private static X509Certificate2? LoadCurrent(IConfigurationSection section) =>
        section[SharedDataProtection.CertificatePathKey] is { Length: > 0 } path
            ? Load(
                path,
                section[SharedDataProtection.CertificatePasswordKey],
                $"{Section}:{SharedDataProtection.CertificatePathKey}",
                $"{Section}:{SharedDataProtection.CertificatePasswordKey}")
            : null;

    private static List<X509Certificate2> LoadPrevious(IConfigurationSection section)
    {
        var certificates = new List<X509Certificate2>();
        foreach (var previous in section.GetSection(SharedDataProtection.PreviousCertificatesKey).GetChildren())
        {
            var setting = $"{Section}:{SharedDataProtection.PreviousCertificatesKey}:{previous.Key}";
            var path = previous[SharedDataProtection.PreviousPathKey];
            if (string.IsNullOrEmpty(path))
            {
                throw new InvalidOperationException(
                    $"{setting}:{SharedDataProtection.PreviousPathKey} is not set, and {setting} needs it to name the PFX file of a previous certificate.");
            }

            certificates.Add(Load(
                path,
                previous[SharedDataProtection.PreviousPasswordKey],
                $"{setting}:{SharedDataProtection.PreviousPathKey}",
                $"{setting}:{SharedDataProtection.PreviousPasswordKey}"));
        }

        return certificates;
    }

    private static X509Certificate2 Load(string path, string? password, string pathSetting, string passwordSetting)
    {
        X509Certificate2 certificate;
        try
        {
            certificate = X509CertificateLoader.LoadPkcs12FromFile(path, password);
        }
        catch (Exception exception) when (exception is CryptographicException or IOException or UnauthorizedAccessException)
        {
            // The loader's message names neither the password nor anything derived from it.
            throw new InvalidOperationException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{pathSetting} is {path}, which could not be read as a PFX file with the password {passwordSetting} gives: {exception.Message}"),
                exception);
        }

        if (!certificate.HasPrivateKey)
        {
            certificate.Dispose();
            throw new InvalidOperationException($"{pathSetting} is {path}, whose certificate has no private key; decrypting the keys needs it.");
        }

        return certificate;
    }
}
