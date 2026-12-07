using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// The proxies whose word is taken for how a request reached them, bound from the <c>ForwardedHeaders</c> section. Only a
/// proxy listed here, or the machine itself, may say the request came over HTTPS or from another address; anyone else
/// could otherwise claim it.
/// </summary>
public sealed record ForwardedHeadersSettings
{
    internal const string SectionName = "ForwardedHeaders";

    /// <summary>
    /// The setting by which ASP.NET reads the forwarded headers itself, <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c>, as
    /// Aspire has it do on Azure Container Apps. ASP.NET then forgets that it trusts the machine itself, and trusts every
    /// sender when no proxy is listed.
    /// </summary>
    internal const string AspNetReadsHeaders = "FORWARDEDHEADERS_ENABLED";

    /// <summary>Single proxies by address, such as <c>10.0.0.5</c>. An entry that is not an address stops the start.</summary>
    public IReadOnlyList<string> KnownProxies { get; init; } = [];

    /// <summary>Networks of proxies, such as <c>10.0.0.0/8</c>. An entry that is not a network stops the start.</summary>
    public IReadOnlyList<string> KnownNetworks { get; init; } = [];

    /// <summary>
    /// How many proxies stand between the browser and the API: 1 for an ingress alone, 2 for a CDN in front of it. Too
    /// few, and every visitor seems to come from the nearest proxy; too many, and a browser could name its own address.
    /// 1 unless set; below 1 stops the start.
    /// </summary>
    public int ForwardLimit { get; init; } = 1;

    /// <summary>
    /// Whether, when ASP.NET reads the headers itself and no proxy is listed, every sender's word is taken. Set it only
    /// where nothing but the platform's ingress can reach the API, as on Azure Container Apps, whose ingress has no fixed
    /// address; anywhere else, a client could name any address and claim HTTPS.
    /// </summary>
    public bool TrustAnyProxy { get; init; }

    /// <param name="aspNetReadsHeaders">Whether <see cref="AspNetReadsHeaders"/> is set.</param>
    /// <exception cref="InvalidOperationException">
    /// An entry is not an address or a network, the limit is below 1, or ASP.NET reads the headers with no proxy listed
    /// and <see cref="TrustAnyProxy"/> is not set.
    /// </exception>
    internal void ThrowIfInvalid(bool aspNetReadsHeaders)
    {
        var proxies = Proxies();
        var networks = Networks();
        if (ForwardLimit < 1)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(ForwardLimit)} is {ForwardLimit}; expected the number of proxies in front of the API, at least 1.");
        }

        if (aspNetReadsHeaders && proxies.Count == 0 && networks.Count == 0 && !TrustAnyProxy)
        {
            throw new InvalidOperationException(
                $"ASPNETCORE_{AspNetReadsHeaders} is set and no proxy is listed, so ASP.NET would take any sender's word for its address and scheme. "
                + $"List the proxies in {SectionName}:{nameof(KnownProxies)} or {nameof(KnownNetworks)}, or, where nothing but the "
                + $"platform's ingress can reach the API, set {SectionName}:{nameof(TrustAnyProxy)} to true.");
        }
    }

    internal void ApplyTo(ForwardedHeadersOptions options)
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
