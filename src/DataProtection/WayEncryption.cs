using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Represents a way's key management configuration, kept out of the container and run only when
/// <c>DataProtection:Protection</c> names <paramref name="Way"/>.
/// </summary>
internal sealed record WayEncryption(string Way, ServiceDescriptor Configuration);
