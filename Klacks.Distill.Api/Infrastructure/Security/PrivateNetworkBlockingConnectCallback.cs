// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// The one connect guard of outbound connections (taken over from the reference implementation; used by the HTTP clients and, in the
/// internet mode, by the mail connection). It resolves the host itself, once, and refuses to open a socket when any resolved address
/// is blocked (<see cref="PrivateNetworkHostClassifier"/>); the socket then goes to the checked addresses themselves, one after the
/// other until one answers, never to the name again. The check sits at the moment of the real connection, so a redirect target or a
/// name that resolves differently later (DNS rebinding) is caught too.
/// A caller may hand in the owner's approvals: a blocked address then passes when it is approved for the port, and only then (the
/// approvals are asked at every connection, never copied); with approvals a public address of one of the server's own interfaces
/// is refused like a blocked one, because a connection to it stays on the server. A caller without approvals may hand in the
/// own addresses to have such an address refused too. A caller whose requests may go through the server's own proxy hands in
/// the noted proxy endpoints: the connection to such an endpoint is opened without the check, because the proxy was set by whoever
/// runs the server, and the destination behind it is checked before the request is sent (<see cref="EnsureAllowedAsync"/>).
/// </summary>
public sealed class PrivateNetworkBlockingConnectCallback
{
    private readonly IHostAddressResolver _resolver;
    private readonly IPrivateDestinationApprovals? _approvals;
    private readonly OperatorProxyEndpoints? _proxies;
    private readonly ILocalAddressSource? _local;
    private readonly Func<IPAddress, int, CancellationToken, ValueTask<Socket>> _open;

    /// <param name="resolver">Resolves the host of the connection</param>
    public PrivateNetworkBlockingConnectCallback(IHostAddressResolver resolver)
        : this(resolver, null, null, OpenSocketAsync)
    {
    }

    /// <param name="resolver">Resolves the host of the connection</param>
    /// <param name="approvals">The private destinations the owner approved</param>
    /// <param name="proxies">The proxy endpoints of the server's own proxy configuration; null when the caller uses no proxy</param>
    public PrivateNetworkBlockingConnectCallback(
        IHostAddressResolver resolver, IPrivateDestinationApprovals approvals, OperatorProxyEndpoints? proxies = null)
        : this(resolver, approvals, proxies, OpenSocketAsync)
    {
    }

    /// <param name="resolver">Resolves the host of the connection</param>
    /// <param name="proxies">The proxy endpoints of the server's own proxy configuration</param>
    /// <param name="local">The server's own addresses, refused too (a connection to them stays on the server); null to leave them out</param>
    public PrivateNetworkBlockingConnectCallback(
        IHostAddressResolver resolver, OperatorProxyEndpoints proxies, ILocalAddressSource? local = null)
        : this(resolver, null, proxies, OpenSocketAsync)
    {
        _local = local;
    }

    /// <param name="resolver">Resolves the host of the connection</param>
    /// <param name="open">Opens the connection to one checked address (replaced in tests)</param>
    internal PrivateNetworkBlockingConnectCallback(
        IHostAddressResolver resolver, Func<IPAddress, int, CancellationToken, ValueTask<Socket>> open)
        : this(resolver, null, null, open)
    {
    }

    internal PrivateNetworkBlockingConnectCallback(
        IHostAddressResolver resolver,
        IPrivateDestinationApprovals? approvals,
        OperatorProxyEndpoints? proxies,
        Func<IPAddress, int, CancellationToken, ValueTask<Socket>> open)
    {
        _resolver = resolver;
        _approvals = approvals;
        _proxies = proxies;
        _open = open;
    }

    public ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken) =>
        ConnectAsync(context.DnsEndPoint.Host, context.DnsEndPoint.Port, cancellationToken);

    public async ValueTask<Stream> ConnectAsync(string host, int port, CancellationToken cancellationToken) =>
        new NetworkStream(await ConnectSocketAsync(host, port, cancellationToken), ownsSocket: true);

    /// <summary>The connected socket itself, for a caller that is not an HTTP client and wraps the socket on its own.</summary>
    /// <param name="host">The name or address to connect to</param>
    /// <param name="port">The port</param>
    /// <param name="cancellationToken">Ends the look-up and the connection attempt</param>
    public async ValueTask<Socket> ConnectSocketAsync(string host, int port, CancellationToken cancellationToken)
    {
        var addresses = await _resolver.ResolveAsync(host, cancellationToken);
        if (addresses.Length == 0)
        {
            throw new SocketException((int)SocketError.HostNotFound);
        }

        if (_proxies?.Contains(host, port) != true && addresses.Any(address => IsRefused(address, port)))
        {
            throw new PrivateNetworkAccessBlockedException(host);
        }

        for (var index = 0; ; index++)
        {
            try
            {
                return await _open(addresses[index], port, cancellationToken);
            }
            catch (SocketException) when (index < addresses.Length - 1 && !cancellationToken.IsCancellationRequested)
            {
            }
        }
    }

    /// <summary>
    /// Checks a destination a proxy will connect to, as far as this server can see it: an address is checked as it is, a name by
    /// what it resolves to here. A name that this server cannot resolve is left to the proxy when the caller says so (a
    /// destination the owner stored), and refused otherwise (a destination that came from elsewhere).
    /// </summary>
    /// <param name="host">The name or address of the destination</param>
    /// <param name="port">The port of the destination</param>
    /// <param name="unknownNamePasses">Whether a name this server cannot resolve is left to the proxy</param>
    /// <param name="cancellationToken">Ends the look-up</param>
    public async ValueTask EnsureAllowedAsync(string host, int port, bool unknownNamePasses, CancellationToken cancellationToken)
    {
        IPAddress[] addresses;
        try
        {
            addresses = await _resolver.ResolveAsync(host, cancellationToken);
        }
        catch (SocketException) when (unknownNamePasses)
        {
            return;
        }
        catch (SocketException)
        {
            throw new PrivateNetworkAccessBlockedException(host);
        }

        if (addresses.Length == 0 && !unknownNamePasses)
        {
            throw new PrivateNetworkAccessBlockedException(host);
        }

        if (addresses.Any(address => IsRefused(address, port)))
        {
            throw new PrivateNetworkAccessBlockedException(host);
        }
    }

    private bool IsRefused(IPAddress address, int port) =>
        _approvals is null
            ? PrivateNetworkHostClassifier.IsBlockedForOutboundRequest(address) || _local?.IsInterfaceAddress(address) == true
            : (PrivateNetworkHostClassifier.IsBlockedForOutboundRequest(address) || _approvals.IsOwnPublicAddress(address))
                && !_approvals.IsApproved(address, port);

    private static async ValueTask<Socket> OpenSocketAsync(IPAddress address, int port, CancellationToken cancellationToken)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(address, port, cancellationToken);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
