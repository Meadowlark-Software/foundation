using Aspire.Hosting.ApplicationModel;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>Represents a custom domain bound to a service, which <c>WithAzureAllowedHosts</c> allows it to answer for.</summary>
/// <param name="Host">The parameter whose value is the host name.</param>
internal sealed record CustomDomainAnnotation(ParameterResource Host) : IResourceAnnotation;
