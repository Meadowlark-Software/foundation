using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Warns once as the app starts, outside Development, when the sign-outs are kept in the process's own cache, which
/// <c>AddCookieSignIn</c> registers when the app registers none: a sign-out then reaches only this instance.
/// </summary>
/// <remarks>
/// A warning, not a refusal to start, since a service run as one instance needs no shared cache; the package cannot
/// tell how many instances run.
/// </remarks>
internal sealed class InProcessSignOutsCheck : IHostedService
{
    private readonly IDistributedCache _cache;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<InProcessSignOutsCheck> _logger;

    public InProcessSignOutsCheck(IDistributedCache cache, IHostEnvironment environment, ILogger<InProcessSignOutsCheck> logger)
    {
        _cache = cache;
        _environment = environment;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_cache is MemoryDistributedCache && !_environment.IsDevelopment())
        {
            WebLog.SignOutsInProcess(_logger);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
