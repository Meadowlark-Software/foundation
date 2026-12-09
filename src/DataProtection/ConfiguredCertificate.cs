using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// The certificate <c>DataProtection:CertificatePath</c> names, loaded the first time it is asked for, with its private
/// key, which decrypting the keys needs.
/// </summary>
internal sealed class ConfiguredCertificate : IDisposable
{
    private const string Path = $"{SharedDataProtection.SectionName}:{SharedDataProtection.CertificatePathKey}";
    private const string Password = $"{SharedDataProtection.SectionName}:{SharedDataProtection.CertificatePasswordKey}";

    private readonly Lazy<X509Certificate2?> _certificate;

    public ConfiguredCertificate(IConfigurationSection section)
    {
        _certificate = new Lazy<X509Certificate2?>(() => Load(section));
    }

    /// <summary>The certificate, or null when no path is set.</summary>
    /// <exception cref="InvalidOperationException">The file cannot be read as a PFX file, or has no private key.</exception>
    public X509Certificate2? Current => _certificate.Value;

    public void Dispose()
    {
        if (_certificate.IsValueCreated)
        {
            _certificate.Value?.Dispose();
        }
    }

    private static X509Certificate2? Load(IConfigurationSection section)
    {
        var path = section[SharedDataProtection.CertificatePathKey];
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        X509Certificate2 certificate;
        try
        {
            certificate = X509CertificateLoader.LoadPkcs12FromFile(path, section[SharedDataProtection.CertificatePasswordKey]);
        }
        catch (Exception exception) when (exception is CryptographicException or IOException or UnauthorizedAccessException)
        {
            // The loader's message names neither the password nor anything derived from it.
            throw new InvalidOperationException(
                $"{Path} is {path}, which could not be read as a PFX file with the password {Password} gives: {exception.Message}",
                exception);
        }

        if (!certificate.HasPrivateKey)
        {
            certificate.Dispose();
            throw new InvalidOperationException($"{Path} is {path}, whose certificate has no private key; decrypting the keys needs it.");
        }

        return certificate;
    }
}
