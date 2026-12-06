using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Hosting;

/// <summary>The <see cref="JobSettings.SectionName"/> section the composition root handed to <c>AddJobSettings</c>.</summary>
internal sealed record JobsConfiguration(IConfiguration Section);
