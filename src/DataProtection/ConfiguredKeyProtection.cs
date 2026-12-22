using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

// Static because it only registers services, before any container exists.

/// <summary>
/// Provides the registration of every known way of encrypting the keys and of the check that chooses one. Building the
/// host reads, checks, and loads nothing.
/// </summary>
/// <remarks>
/// Resolving <c>IDataProtectionProvider</c>, as the cookie handler's options do when validated on start, creates the
/// <see cref="KeyManagementOptions"/>. Neither the check nor any encryptor may run then, so a wrapper around the store
/// runs the check before each read or write, and <see cref="ChosenWayEncryptor"/> creates the chosen way's encryptor on
/// first use. ASP.NET only logs a failure to read the key ring on start, so a hosted service also runs the check when the
/// host starts.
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
