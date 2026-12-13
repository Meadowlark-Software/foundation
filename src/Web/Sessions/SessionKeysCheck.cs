using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Refuses to start, outside Development, when the app never said where the data protection keys that open its sessions
/// are kept. ASP.NET then picks a place by itself, in a container one that goes with it, so each restart would sign
/// everyone out and each instance refuse the others' sessions.
/// </summary>
/// <remarks>
/// It cannot tell whether the place ASP.NET would pick lasts, so it asks for one to be named rather than guess. A
/// provider of the app's own, not ASP.NET's, keeps its keys as the app chose, so it is let be.
/// </remarks>
internal sealed class SessionKeysCheck : IHostedService
{
    private readonly IOptionsMonitor<CookieAuthenticationOptions> _cookies;
    private readonly IOptions<KeyManagementOptions> _keys;
    private readonly IHostEnvironment _environment;

    public SessionKeysCheck(IOptionsMonitor<CookieAuthenticationOptions> cookies, IOptions<KeyManagementOptions> keys, IHostEnvironment environment)
    {
        _cookies = cookies;
        _keys = keys;
        _environment = environment;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_environment.IsDevelopment())
        {
            return Task.CompletedTask;
        }

        var provider = _cookies.Get(CookieAuthenticationDefaults.AuthenticationScheme).DataProtectionProvider;
        var isAspNets = provider?.GetType().Assembly == typeof(KeyManagementOptions).Assembly;
        if (isAspNets && _keys.Value.XmlRepository is null)
        {
            throw new InvalidOperationException(
                $"Nothing says where the data protection keys that open the sessions are kept, in the {_environment.EnvironmentName} environment, so a "
                + "restart could sign everyone out and one instance refuse another's sessions. Keep them in the database with "
                + "AddPostgresDataProtection, from Meadowlark.Foundation.Persistence.Postgres, or name another place that lasts, such as "
                + "builder.Services.AddDataProtection().PersistKeysToFileSystem(directory) on a mounted volume; only Development may leave it out.");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
