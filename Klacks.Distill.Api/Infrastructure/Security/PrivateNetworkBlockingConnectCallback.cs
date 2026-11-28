// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Sockets;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// Connect callback of the discovery client (taken over from the reference implementation). It resolves the host itself and refuses
/// to open a socket when any resolved address is blocked (<see cref="PrivateNetworkHostClassifier"/>); the check sits at the moment of
/// the real connection, so a redirect target or a name that resolves differently later (DNS rebinding) is caught too.
/// </summary>
/// <param name="resolver">Resolves the host of the connection</param>
public sealed class PrivateNetworkBlockingConnectCallback(IHostAddressResolver resolver)
{
    public ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken) =>
        ConnectAsync(context.DnsEndPoint.Host, context.DnsEndPoint.Port, cancellationToken);

    public async ValueTask<Stream> ConnectAsync(string host, int port, CancellationToken cancellationToken)
    {
        var addresses = await resolver.ResolveAsync(host, cancellationToken);
        if (addresses.Length == 0)
        {
            throw new SocketException((int)SocketError.HostNotFound);
        }

        if (addresses.Any(PrivateNetworkHostClassifier.IsBlockedForOutboundRequest))
        {
            throw new PrivateNetworkAccessBlockedException(host);
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses[0], port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
