using Meadowlark.Foundation.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.ServiceDefaults.Health;

/// <summary>Refuses a port outside 0 to 65535, naming the value set.</summary>
internal sealed class HealthEndpointSettingsValidator : IValidateOptions<HealthEndpointSettings>
{
    private readonly IConfiguration _configuration;

    public HealthEndpointSettingsValidator(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public ValidateOptionsResult Validate(string? name, HealthEndpointSettings options)
    {
        var check = new SettingsCheck(HealthEndpointSettings.SectionName)
            .RejectUnknownKeys(_configuration, typeof(HealthEndpointSettings))
            .Validate(options);
        return check.Problems.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(check.Problems);
    }
}
