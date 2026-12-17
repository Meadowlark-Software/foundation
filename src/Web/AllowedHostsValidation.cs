using Microsoft.AspNetCore.HostFiltering;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web;

/// <summary>Fails startup outside Development when <c>AllowedHosts</c> allows any host.</summary>
/// <remarks>
/// ASP.NET treats an unset <c>AllowedHosts</c>, <c>0.0.0.0</c>, and <c>[::]</c> as <c>*</c>, so all are refused. A request
/// for another host, as with DNS rebinding or a poisoned password reset link, is then answered 400. A subdomain wildcard,
/// such as <c>*.example.com</c>, is allowed.
/// </remarks>
internal sealed class AllowedHostsValidation : IValidateOptions<HostFilteringOptions>
{
    internal const string Key = "AllowedHosts";

    /// <summary>The entries ASP.NET's host filtering treats as allowing any host.</summary>
    private static readonly HashSet<string> AnyHost = new(["*", "0.0.0.0", "[::]"], StringComparer.Ordinal);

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

        return options.AllowedHosts.Count == 0 || options.AllowedHosts.Any(AnyHost.Contains)
            ? ValidateOptionsResult.Fail(
                $"{Key} is '*', '0.0.0.0' or '[::]', or not set, in the {_environment.EnvironmentName} environment, so the service would answer a request "
                + $"for any host. Set {Key} to the host names it is reached by, separated by ';', such as 'app.example.com;www.example.com'; "
                + "only Development may leave it out.")
            : ValidateOptionsResult.Success;
    }
}
