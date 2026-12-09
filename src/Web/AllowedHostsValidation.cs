using Microsoft.AspNetCore.HostFiltering;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Refuses to start outside Development when <c>AllowedHosts</c> lets a request name any host, so a deployed service
/// answers only for the names it is reached by.
/// </summary>
/// <remarks>
/// ASP.NET treats an unset <c>AllowedHosts</c> as <c>*</c>, so both are refused. A request that names another host, as
/// DNS rebinding or a poisoned link in a password reset would, is then answered 400 before anything reads it. A
/// wildcard of subdomains, such as <c>*.example.com</c>, names the hosts it allows, so it is not refused.
/// </remarks>
internal sealed class AllowedHostsValidation : IValidateOptions<HostFilteringOptions>
{
    internal const string Key = "AllowedHosts";

    private readonly IHostEnvironment _environment;

    public AllowedHostsValidation(IHostEnvironment environment)
    {
        _environment = environment;
    }

    public ValidateOptionsResult Validate(string? name, HostFilteringOptions options)
    {
        if (name != Options.DefaultName || _environment.IsDevelopment())
        {
            return ValidateOptionsResult.Skip;
        }

        return options.AllowedHosts.Count == 0 || options.AllowedHosts.Contains("*", StringComparer.Ordinal)
            ? ValidateOptionsResult.Fail(
                $"{Key} is '*', or not set, in the {_environment.EnvironmentName} environment, so the service would answer a request "
                + $"for any host. Set {Key} to the host names it is reached by, separated by ';', such as 'app.example.com;www.example.com'; "
                + "only Development may leave it out.")
            : ValidateOptionsResult.Success;
    }
}
