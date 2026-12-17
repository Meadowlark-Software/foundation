using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ServiceNodes;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>Provides extension methods that encrypt a Docker Compose service's data protection keys with a certificate file.</summary>
public static class CertificateDataProtectionBuilderExtensions
{
    /// <summary>The name of the parameter that holds the path of the PFX file on the Docker host. Every service shares it.</summary>
    public const string CertificateFileParameter = "data-protection-certificate-file";

    /// <summary>The name of the secret parameter that holds the PFX file's password. Every service shares it.</summary>
    public const string CertificatePasswordParameter = "data-protection-certificate-password";

    /// <summary>The path at which the certificate is mounted in the service's container.</summary>
    public const string CertificatePath = "/run/secrets/data-protection.pfx";

    // The names Meadowlark.Foundation.DataProtection reads from its section.
    internal const string ProtectionVariable = "DataProtection__Protection";
    internal const string ProtectionWay = "Certificate";
    internal const string PathVariable = "DataProtection__CertificatePath";
    internal const string PasswordVariable = "DataProtection__CertificatePassword";

    private const string VolumeName = "data-protection-certificate";

    /// <summary>
    /// Configures the service to encrypt its data protection keys with a certificate when it is published to Docker Compose.
    /// Otherwise, does nothing.
    /// </summary>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, which reads its keys' protection with <c>SharedDataProtection.FromConfiguration</c>.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Mounts the PFX file that the <see cref="CertificateFileParameter"/> parameter names on the Docker host, read-only, at
    /// <see cref="CertificatePath"/>, and sets <c>DataProtection__Protection</c> to <c>Certificate</c>,
    /// <c>DataProtection__CertificatePath</c> to that path, and <c>DataProtection__CertificatePassword</c> to the
    /// <see cref="CertificatePasswordParameter"/> secret parameter. Every service shares the two parameters, which are added
    /// only when a service is published to Compose.
    /// </para>
    /// <para>
    /// Every process that shares the keys must have the same certificate. Losing it signs everyone out and leaves the
    /// protected data unreadable, so keep a copy apart from the server.
    /// </para>
    /// <para>
    /// A service is published to Compose when it is bound to a Compose environment with <c>WithComputeEnvironment</c>, or
    /// when that environment is the app host's only compute environment.
    /// </para>
    /// </remarks>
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
