using System.Net;
using System.Net.Sockets;

namespace Meadowlark.Foundation.Http;

// Static because it holds nothing between connections.

/// <summary>Provides connections to public addresses only.</summary>
internal static class PublicConnection
{
    // Checks the addresses that it then connects to, so a name that resolves differently the second time gains nothing.
    public static async ValueTask<Stream> OpenAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
        var allowed = Array.FindAll(addresses, PublicAddresses.Include);
        if (allowed.Length == 0)
        {
            throw new HttpRequestException(
                $"{host} has no public address, so the client does not connect to it. "
                + $"If the source is on a private network, set {nameof(SourceClientOptions.AllowsPrivateAddresses)}.");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, cancellationToken).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
