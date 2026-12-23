using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Detects requests whose forwarded scheme was ignored because the proxy is not listed, logs each proxy address once, and
/// refuses them outside development.
/// </summary>
/// <remarks>
/// When the headers are ignored, every visitor appears to come from the proxy over plain HTTP, and ASP.NET logs this only
/// at debug level. Only <c>X-Forwarded-Proto</c> counts, because <c>X-Forwarded-For</c> alone may come from a proxy in
/// front of the browser.
/// </remarks>
internal sealed class UnlistedProxyGuard
{
    /// <summary>The maximum number of addresses remembered, so the set cannot grow without bound.</summary>
    public const int MostAddresses = 64;

    private readonly ConcurrentDictionary<string, bool> _logged = new(StringComparer.Ordinal);
    private readonly ILogger<UnlistedProxyGuard> _logger;
    private readonly bool _refuses;

    public UnlistedProxyGuard(ILogger<UnlistedProxyGuard> logger, bool refuses)
    {
        _logger = logger;
        _refuses = refuses;
    }

    /// <summary>Determines whether the request may continue.</summary>
    /// <remarks>Runs after the forwarded headers middleware, which moves a scheme it reads to <c>X-Original-Proto</c>.</remarks>
    public bool Allows(HttpContext context)
    {
        if (!context.Request.Headers.ContainsKey("X-Forwarded-Proto")
            || context.Request.Headers.ContainsKey("X-Original-Proto")
            || context.Connection.RemoteIpAddress is not { } address)
        {
            return true;
        }

        var shown = address.ToString();
        if (_logged.Count < MostAddresses && _logged.TryAdd(shown, true))
        {
            if (_refuses)
            {
                WebLog.UnlistedProxyRefused(_logger, shown);
            }
            else
            {
                WebLog.UnlistedProxy(_logger, shown);
            }
        }

        return !_refuses;
    }
}
