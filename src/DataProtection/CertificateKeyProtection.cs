using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// The built-in <c>Certificate</c> way: <c>CertificatePath</c> names a PFX file, such as a mounted secret, and
/// <c>CertificatePassword</c> is its password, if it has one.
/// </summary>
/// <remarks>Static because it holds only the way, which registers services.</remarks>
internal static class CertificateKeyProtection
{
    public static KeyProtectionWay Way { get; } = new()
    {
        RequiredSettings = [SharedDataProtection.CertificatePathKey],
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
