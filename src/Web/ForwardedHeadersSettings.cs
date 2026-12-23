using Meadowlark.Foundation.Hosting;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Represents the proxies trusted to forward a request's scheme and client address, bound from the
/// <c>ForwardedHeaders</c> configuration section.
/// </summary>
/// <remarks>
/// Only a listed proxy, or the local machine, may say that a request came over HTTPS or from another address.
/// </remarks>
public sealed record ForwardedHeadersSettings : ICheckedSettings
{
    internal const string SectionName = "ForwardedHeaders";

    /// <summary>
    /// The setting, <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c>, that makes ASP.NET read the forwarded headers itself.
    /// ASP.NET then no longer trusts the local machine, and trusts every sender when no proxy is listed.
    /// </summary>
    internal const string AspNetReadsHeaders = "FORWARDEDHEADERS_ENABLED";

    /// <summary>Gets the addresses of trusted proxies, such as <c>10.0.0.5</c>. The default is empty.</summary>
    /// <remarks>An entry that is not an IP address stops the app from starting.</remarks>
    public IReadOnlyList<string> KnownProxies { get; init; } = [];

    /// <summary>Gets the networks of trusted proxies, such as <c>10.0.0.0/8</c>. The default is empty.</summary>
    /// <remarks>An entry that is not a network stops the app from starting.</remarks>
    public IReadOnlyList<string> KnownNetworks { get; init; } = [];

    /// <summary>
    /// Gets the number of proxies between the browser and the API, such as 1 for an ingress or 2 for a CDN in front of
    /// one. The default is 1.
    /// </summary>
    /// <remarks>
    /// If the value is too low, every visitor appears to come from the nearest proxy. If it is too high, a client can spoof
    /// its address. A value below 1 stops the app from starting.
    /// </remarks>
    public int ForwardLimit { get; init; } = 1;

    /// <summary>
    /// Gets a value indicating whether every sender is trusted when <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> is set and no
    /// proxy is listed. The default is <see langword="false"/>.
    /// </summary>
    /// <remarks>
    /// When that setting is on, ASP.NET reads the headers itself and no longer trusts the local machine, so the app
    /// fails to start unless a proxy is listed or this is <see langword="true"/>. Set it only where nothing but the
    /// platform's ingress can reach the API, as on Azure Container Apps, whose ingress has no fixed address; anywhere
    /// else, a client could spoof any address and claim HTTPS.
    /// </remarks>
    public bool TrustAnyProxy { get; init; }

    void ICheckedSettings.Check(SettingsCheck check)
    {
        for (var index = 0; index < KnownProxies.Count; index++)
        {
            check.Require(IPAddress.TryParse(KnownProxies[index], out _), $"{nameof(KnownProxies)}:{index}", $"an IP address; it is '{KnownProxies[index]}'");
        }

        for (var index = 0; index < KnownNetworks.Count; index++)
        {
            check.Require(
                System.Net.IPNetwork.TryParse(KnownNetworks[index], out _),
                $"{nameof(KnownNetworks)}:{index}",
                $"a network such as 10.0.0.0/8; it is '{KnownNetworks[index]}'");
        }

        check.Require(ForwardLimit >= 1, nameof(ForwardLimit), $"the number of proxies in front of the API, at least 1; it is {ForwardLimit}");
    }

    /// <summary>
    /// Requires a listed proxy, or <see cref="TrustAnyProxy"/>, when <paramref name="aspNetReadsHeaders"/> is
    /// <see langword="true"/>, since ASP.NET would otherwise trust any sender.
    /// </summary>
    internal void CheckReading(SettingsCheck check, bool aspNetReadsHeaders) => check.Require(
        !aspNetReadsHeaders || TrustAnyProxy || KnownProxies.Count > 0 || KnownNetworks.Count > 0,
        nameof(TrustAnyProxy),
        $"true, or a proxy listed in {SectionName}:{nameof(KnownProxies)} or {nameof(KnownNetworks)}, while ASPNETCORE_{AspNetReadsHeaders} " +
        "is set, because ASP.NET otherwise trusts the address and scheme that any sender gives; set it to true only where nothing but the platform's ingress can reach the API");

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

    private List<IPAddress> Proxies() => [.. KnownProxies.Select(IPAddress.Parse)];

    private List<System.Net.IPNetwork> Networks() => [.. KnownNetworks.Select(System.Net.IPNetwork.Parse)];
}
