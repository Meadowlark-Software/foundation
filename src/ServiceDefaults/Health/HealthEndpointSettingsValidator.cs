using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.ServiceDefaults.Health;

/// <summary>Refuses a port outside 0 to 65535, naming the value set.</summary>
internal sealed class HealthEndpointSettingsValidator : IValidateOptions<HealthEndpointSettings>
{
    private const int MaxPort = 65535;

    public ValidateOptionsResult Validate(string? name, HealthEndpointSettings options) => options.Port is null or (>= 0 and <= MaxPort)
        ? ValidateOptionsResult.Success
        : ValidateOptionsResult.Fail(
            $"{HealthEndpointSettings.SectionName}:{nameof(HealthEndpointSettings.Port)} is {options.Port}; expected a port from 0 to {MaxPort}, or none for no health server.");
}
