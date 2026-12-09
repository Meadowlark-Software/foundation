using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Registers every known way of encrypting the keys, and what checks the settings and picks one, so that nothing is
/// read, checked or loaded until the key ring is first read or written.
/// </summary>
/// <remarks>
/// Static because it only registers services, before any container exists. Resolving <c>IDataProtectionProvider</c>, as
/// the cookie handler's options do when they are checked on start, already makes the <see cref="KeyManagementOptions"/>,
/// so neither the check nor any way's encryptor may run as those options are made: the store is wrapped to check first,
/// and the encryptor is one that makes the chosen way's when it is first asked to encrypt. ASP.NET's own read of the key
/// ring as the host starts only logs a failure, so a hosted service checks too, when the host is started rather than
/// only built.
/// </remarks>
internal static class ConfiguredKeyProtection
{
    public static void Register(
        IDataProtectionBuilder protection,
        IConfigurationSection section,
        IHostEnvironment environment,
        IReadOnlyDictionary<string, KeyProtectionWay> known)
    {
        var services = protection.Services;
        var encryptions = new List<WayEncryption>();
        foreach (var (name, way) in known)
        {
            var before = new HashSet<ServiceDescriptor>(services, ReferenceEqualityComparer.Instance);
            way.Register(protection, section);
            foreach (var descriptor in services.Where(descriptor => !before.Contains(descriptor) && SetsEncryptor(descriptor)).ToList())
            {
                services.Remove(descriptor);
                encryptions.Add(new WayEncryption(name, descriptor));
            }
        }

        var check = new KeyProtectionCheck(section, environment, known);
        services.AddSingleton(provider => new ChosenWayEncryptor(check, section, encryptions, provider));
        services.AddSingleton<IPostConfigureOptions<KeyManagementOptions>>(provider => new KeyProtectionOptions(
            check,
            provider.GetRequiredService<ChosenWayEncryptor>()));
        services.AddHostedService(provider => new KeyProtectionStartCheck(
            check,
            provider.GetRequiredService<ChosenWayEncryptor>(),
            provider.GetService<ConfiguredCertificate>()));
    }

    private static bool SetsEncryptor(ServiceDescriptor descriptor) =>
        descriptor.ServiceType == typeof(IConfigureOptions<KeyManagementOptions>) && !descriptor.IsKeyedService;
}
