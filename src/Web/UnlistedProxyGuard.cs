using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Finds a request whose scheme a proxy forwarded but which was not read, because the proxy is not listed, and logs its
/// address once. Unread, every visitor seems to come from the proxy over plain HTTP, so outside development the request is
/// refused rather than answered as if it were; ASP.NET notes it only at debug level.
/// </summary>
/// <remarks>
/// Only <c>X-Forwarded-Proto</c> counts: a reverse proxy in front of the API adds it, while <c>X-Forwarded-For</c> alone may
/// come from a proxy in front of the browser, such as an office's.
/// </remarks>
internal sealed class UnlistedProxyGuard
{
    /// <summary>The most addresses remembered, so headers from everywhere cannot grow the set without end.</summary>
    public const int MostAddresses = 64;

    private readonly ConcurrentDictionary<string, bool> _logged = new(StringComparer.Ordinal);
    private readonly ILogger<UnlistedProxyGuard> _logger;
    private readonly bool _refuses;

    public UnlistedProxyGuard(ILogger<UnlistedProxyGuard> logger, bool refuses)
    {
        _logger = logger;
        _refuses = refuses;
    }

    /// <summary>
    /// Whether the request may go on. Runs after the forwarded headers are read, which moves a scheme it reads to
    /// <c>X-Original-Proto</c>.
    /// </summary>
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
