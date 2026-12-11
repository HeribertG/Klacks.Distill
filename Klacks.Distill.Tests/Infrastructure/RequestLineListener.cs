// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// A tiny HTTP endpoint on the loopback interface for tests: it notes the first line of every request it gets (the request line,
/// which for a proxy names the destination) and answers each with the given status and no body, then closes the connection.
/// </summary>
internal sealed class RequestLineListener : IDisposable
{
    private const int MaxHeadBytes = 16 * 1024;

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stopped = new();
    private readonly string _answer;

    internal RequestLineListener(HttpStatusCode status)
    {
        _answer = $"HTTP/1.1 {(int)status} Test\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = AcceptAsync();
    }

    internal int Port { get; }

    internal List<string> RequestLines { get; } = [];

    public void Dispose()
    {
        _stopped.Cancel();
        _listener.Stop();
        _stopped.Dispose();
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (!_stopped.IsCancellationRequested)
            {
                using var client = await _listener.AcceptTcpClientAsync(_stopped.Token);
                await using var stream = client.GetStream();
                var head = await ReadHeadAsync(stream);
                lock (RequestLines)
                {
                    RequestLines.Add(head.Split("\r\n", 2)[0]);
                }

                await stream.WriteAsync(Encoding.ASCII.GetBytes(_answer), _stopped.Token);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException or IOException)
        {
        }
    }

    private async Task<string> ReadHeadAsync(NetworkStream stream)
    {
        var buffer = new byte[MaxHeadBytes];
        var length = 0;
        while (length < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(length), _stopped.Token);
            if (read == 0)
            {
                break;
            }

            length += read;
            if (Encoding.ASCII.GetString(buffer, 0, length).Contains("\r\n\r\n", StringComparison.Ordinal))
            {
                break;
            }
        }

        return Encoding.ASCII.GetString(buffer, 0, length);
    }
}
