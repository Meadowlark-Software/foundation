using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Warns, once per address, that a proxy's forwarded headers were not read because it is not listed. ASP.NET notes it
/// only at debug level, and unread, every visitor seems to come from the proxy over plain HTTP.
/// </summary>
internal sealed class UnlistedProxyWarning
{
    /// <summary>The most addresses remembered, so headers from everywhere cannot grow the set without end.</summary>
    public const int MostAddresses = 64;

    private readonly ConcurrentDictionary<string, bool> _warned = new(StringComparer.Ordinal);
    private readonly ILogger<UnlistedProxyWarning> _logger;

    public UnlistedProxyWarning(ILogger<UnlistedProxyWarning> logger)
    {
        _logger = logger;
    }

    /// <summary>Runs after the forwarded headers are read, which moves a scheme it reads to <c>X-Original-Proto</c>.</summary>
    public void Check(HttpContext context)
    {
        if (!context.Request.Headers.ContainsKey("X-Forwarded-Proto")
            || context.Request.Headers.ContainsKey("X-Original-Proto")
            || context.Connection.RemoteIpAddress is not { } address)
        {
            return;
        }

        var shown = address.ToString();
        if (_warned.Count < MostAddresses && _warned.TryAdd(shown, true))
        {
            WebLog.UnlistedProxy(_logger, shown);
        }
    }
}
