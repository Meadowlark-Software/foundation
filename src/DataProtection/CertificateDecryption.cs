using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

// Static because it only builds a registration.

/// <summary>
/// Provides the registration that lets ASP.NET decrypt keys encrypted with the configured or a previous certificate,
/// whichever way encrypts new keys.
/// </summary>
/// <remarks>
/// On Linux, ASP.NET cannot find the certificates in a certificate store. It keeps the certificates it decrypts with in
/// options of an internal type that only <c>UnprotectKeysWithAnyCertificate</c> configures, and only with certificates
/// already loaded. So that call is made on a separate collection: once with none, for the service type, and again when
/// first resolved, with the loaded certificates.
/// </remarks>
internal static class CertificateDecryption
{
    public static ServiceDescriptor Descriptor()
    {
        var serviceType = Registration([]).ServiceType;
        return ServiceDescriptor.Singleton(serviceType, services =>
        {
            return Registration([.. services.GetRequiredService<ConfiguredCertificate>().All]).ImplementationInstance
                ?? throw new InvalidOperationException("UnprotectKeysWithAnyCertificate no longer registers an instance; read its registration again.");
        });
    }

    private static ServiceDescriptor Registration(X509Certificate2[] certificates)
    {
        var services = new ServiceCollection();
        new CollectionBuilder(services).UnprotectKeysWithAnyCertificate(certificates);

        // Besides it, the call registers the options services themselves, which are open generic.
        var configurations = services
            .Where(descriptor => descriptor.ServiceType.IsConstructedGenericType
                && descriptor.ServiceType.GetGenericTypeDefinition() == typeof(IConfigureOptions<>))
            .ToList();
        return configurations.Count == 1
            ? configurations[0]
            : throw new InvalidOperationException(
                $"UnprotectKeysWithAnyCertificate registered {configurations.Count} options configurations, not the one expected; read its registration again.");
    }

    private sealed record CollectionBuilder(IServiceCollection Services) : IDataProtectionBuilder;
}
