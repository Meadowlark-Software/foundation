using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

// Static because it holds only the way, which registers services.

/// <summary>
/// Provides the built-in <c>Certificate</c> way, which reads a PFX file from <c>CertificatePath</c> with the optional
/// password <c>CertificatePassword</c>.
/// </summary>
internal static class CertificateKeyProtection
{
    public static KeyProtectionWay Way { get; } = new()
    {
        RequiredSettings = [SharedDataProtection.CertificatePathKey],
        OptionalSettings = [SharedDataProtection.CertificatePasswordKey, SharedDataProtection.PreviousCertificatesKey],
        Register = Register,
    };

    private static void Register(IDataProtectionBuilder protection, IConfigurationSection section)
    {
        protection.Services.TryAddSingleton(_ => new ConfiguredCertificate(section));
        protection.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(services => new CertificateEncryption(
            services.GetRequiredService<ConfiguredCertificate>(),
            services.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance));
        protection.Services.Add(CertificateDecryption.Descriptor());
    }
}
