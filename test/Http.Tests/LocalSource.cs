using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Meadowlark.Foundation.Http.Tests;

/// <summary>Represents a source on this machine, which answers one request.</summary>
internal sealed class LocalSource : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Task _answered;

    public LocalSource(string body)
    {
        _listener.Start();
        _answered = AnswerAsync(body);
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public bool WasReached => _answered.IsCompleted;

    public void Dispose() => _listener.Dispose();

    private async Task AnswerAsync(string body)
    {
        using var client = await _listener.AcceptTcpClientAsync();
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync() is { Length: > 0 })
        {
        }

        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}"));
    }
}
