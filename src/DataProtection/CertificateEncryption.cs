using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Represents the options configuration that encrypts new keys with the configured certificate, as
/// <c>ProtectKeysWithCertificate</c> does.
/// </summary>
internal sealed class CertificateEncryption : IConfigureOptions<KeyManagementOptions>
{
    private readonly ConfiguredCertificate _certificate;
    private readonly ILoggerFactory _loggers;

    public CertificateEncryption(ConfiguredCertificate certificate, ILoggerFactory loggers)
    {
        _certificate = certificate;
        _loggers = loggers;
    }

    public void Configure(KeyManagementOptions options) =>
        options.XmlEncryptor = new CertificateXmlEncryptor(
            _certificate.Current
                ?? throw new InvalidOperationException("The certificate way ran with no certificate path; the check that runs first should have refused."),
            _loggers);
}
