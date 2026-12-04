using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// The proxies whose word is taken for how a request reached them. Only a proxy listed here, or the machine itself, may
/// say the request came over HTTPS or from another address; anyone else could otherwise claim it.
/// </summary>
internal sealed record ForwardedHeadersSettings
{
    public const string SectionName = "ForwardedHeaders";

    /// <summary>Single proxies by address, such as <c>10.0.0.5</c>.</summary>
    public IReadOnlyList<string> KnownProxies { get; init; } = [];

    /// <summary>Networks of proxies, such as <c>10.0.0.0/8</c>.</summary>
    public IReadOnlyList<string> KnownNetworks { get; init; } = [];

    /// <summary>
    /// How many proxies stand between the browser and the API: 1 for an ingress alone, 2 for a CDN in front of it. Too
    /// few, and every visitor seems to come from the nearest proxy; too many, and a browser could name its own address.
    /// </summary>
    public int ForwardLimit { get; init; } = 1;

    /// <exception cref="InvalidOperationException">An entry is not an address or a network, or the limit is below 1.</exception>
    public void ThrowIfInvalid()
    {
        _ = Proxies();
        _ = Networks();
        if (ForwardLimit < 1)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(ForwardLimit)} is {ForwardLimit}; expected the number of proxies in front of the API, at least 1.");
        }
    }

    public void ApplyTo(ForwardedHeadersOptions options)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = ForwardLimit;
        foreach (var proxy in Proxies())
        {
            options.KnownProxies.Add(proxy);
        }

        foreach (var network in Networks())
        {
            options.KnownIPNetworks.Add(network);
        }
    }

    private List<IPAddress> Proxies() =>
    [
        .. KnownProxies.Select(proxy => IPAddress.TryParse(proxy, out var address)
            ? address
            : throw new InvalidOperationException($"{SectionName}:{nameof(KnownProxies)} has '{proxy}', which is not an IP address.")),
    ];

    private List<System.Net.IPNetwork> Networks() =>
    [
        .. KnownNetworks.Select(network => System.Net.IPNetwork.TryParse(network, out var parsed)
            ? parsed
            : throw new InvalidOperationException($"{SectionName}:{nameof(KnownNetworks)} has '{network}', which is not a network such as 10.0.0.0/8.")),
    ];
}
