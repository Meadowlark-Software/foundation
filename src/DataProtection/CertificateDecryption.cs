using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Lets ASP.NET decrypt keys encrypted with the configured certificate, which on Linux it cannot find in a certificate
/// store, whichever way new keys are encrypted with.
/// </summary>
/// <remarks>
/// Static because it only builds a registration. ASP.NET keeps the certificates it decrypts with in options of an
/// internal type, which only <c>UnprotectKeysWithAnyCertificate</c> configures, and only with certificates loaded
/// already. So the registration is that call's, made on a collection of its own: once with none, for the service type,
/// and again when first resolved, with the certificate loaded then.
/// </remarks>
internal static class CertificateDecryption
{
    public static ServiceDescriptor Descriptor()
    {
        var serviceType = Registration([]).ServiceType;
        return ServiceDescriptor.Singleton(serviceType, services =>
        {
            X509Certificate2[] certificates = services.GetRequiredService<ConfiguredCertificate>().Current is { } certificate ? [certificate] : [];
            return Registration(certificates).ImplementationInstance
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
