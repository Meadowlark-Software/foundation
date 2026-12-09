using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ServiceNodes;

namespace Meadowlark.Foundation.AppHost;

/// <summary>Data protection keys encrypted with a certificate file, for a service published to Docker Compose.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class CertificateDataProtectionBuilderExtensions
{
    /// <summary>The parameter naming the PFX file on the Docker host, shared by every service.</summary>
    public const string CertificateFileParameter = "data-protection-certificate-file";

    /// <summary>The secret parameter holding the PFX file's password, shared by every service.</summary>
    public const string CertificatePasswordParameter = "data-protection-certificate-password";

    /// <summary>Where the certificate is mounted in the service's container.</summary>
    public const string CertificatePath = "/run/secrets/data-protection.pfx";

    // The names Meadowlark.Foundation.DataProtection reads from its section.
    internal const string ProtectionVariable = "DataProtection__Protection";
    internal const string ProtectionWay = "Certificate";
    internal const string PathVariable = "DataProtection__CertificatePath";
    internal const string PasswordVariable = "DataProtection__CertificatePassword";

    private const string VolumeName = "data-protection-certificate";

    /// <summary>
    /// Published to Docker Compose, has the service encrypt its data protection keys with a certificate: mounts the PFX
    /// file the parameter <see cref="CertificateFileParameter"/> names on the Docker host, read-only, at
    /// <see cref="CertificatePath"/>, and sets <c>DataProtection__Protection</c> to <c>Certificate</c>,
    /// <c>DataProtection__CertificatePath</c> to that path and <c>DataProtection__CertificatePassword</c> to the secret
    /// parameter <see cref="CertificatePasswordParameter"/>. Every service this is called for shares the two parameters,
    /// which are added only once a service is published to Compose. Run here, or published anywhere else, it changes
    /// nothing.
    /// </summary>
    /// <remarks>
    /// These are the settings <c>Meadowlark.Foundation.DataProtection</c>'s <c>Certificate</c> way reads through
    /// <c>SharedDataProtection.FromConfiguration</c>. Every process that shares the keys must be given the same certificate,
    /// and losing it signs everyone out and leaves whatever the keys protected unreadable, so keep a copy apart from the
    /// server. The service is published to Compose when it is bound to a Compose environment with
    /// <c>WithComputeEnvironment</c>, or when that environment is the app host's only compute environment.
    /// </remarks>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, which reads its keys' protection with <c>SharedDataProtection.FromConfiguration</c>.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    public static IResourceBuilder<T> WithCertificateDataProtection<T>(this IResourceBuilder<T> service)
        where T : IResourceWithEnvironment
    {
        var builder = service.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return service;
        }

        // Decided as the app starts, once the service's environment is known, and before the publisher reads the model or
        // the deploy asks for its parameters, so a deploy to anywhere else is never asked for the certificate. A Compose
        // customization added for a service that is not published to Compose stops the publish too.
        IResourceBuilder<ParameterResource>? password = null;
        builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
        {
            if (PublishTarget.EnvironmentOf(service.Resource, started.Model.Resources) is not DockerComposeEnvironmentResource)
            {
                return Task.CompletedTask;
            }

            var file = ParameterOf(builder, CertificateFileParameter, secret: false);
            password = ParameterOf(builder, CertificatePasswordParameter, secret: true);
            service.WithAnnotation(new DockerComposeServiceCustomizationAnnotation((composeResource, composeService) =>
                composeService.Volumes.Add(new Volume
                {
                    Name = VolumeName,
                    Type = "bind",
                    Source = file.AsEnvironmentPlaceholder(composeResource),
                    Target = CertificatePath,
                    ReadOnly = true,
                })));
            return Task.CompletedTask;
        });

        return service.WithEnvironment(context =>
        {
            if (password is not null)
            {
                context.EnvironmentVariables[ProtectionVariable] = ProtectionWay;
                context.EnvironmentVariables[PathVariable] = CertificatePath;
                context.EnvironmentVariables[PasswordVariable] = password.Resource;
            }
        });
    }

    // Shared, so every service mounts the same file and is given the same password.
    private static IResourceBuilder<ParameterResource> ParameterOf(IDistributedApplicationBuilder builder, string name, bool secret) =>
        builder.Resources.OfType<ParameterResource>().SingleOrDefault(parameter => parameter.Name == name) is { } existing
            ? builder.CreateResourceBuilder(existing)
            : builder.AddParameter(name, secret);
}
