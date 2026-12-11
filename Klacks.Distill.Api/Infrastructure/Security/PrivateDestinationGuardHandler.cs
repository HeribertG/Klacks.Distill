// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// The part of the private-destination check that a connect guard cannot do when a request goes through the server's own proxy:
/// there the connection goes to the proxy and the proxy connects to the destination. Before such a request is sent, the destination
/// is checked as far as this server can see it (<see cref="PrivateNetworkBlockingConnectCallback.EnsureAllowedAsync"/>), and the proxy
/// endpoint is noted so the connect guard lets the connection to the proxy through. A request without a proxy passes unchanged and is
/// checked by the connect guard itself; one that goes straight to a noted proxy endpoint is checked here, because the connect guard
/// would let it through. A refusal has the same shape as one of the connect guard: an <see cref="HttpRequestException"/> whose inner
/// exception is <see cref="PrivateNetworkAccessBlockedException"/>. Synchronous sending is refused, because it would skip this check.
/// </summary>
/// <param name="guard">The connect guard with the owner's approvals; null switches the handler off (local mode)</param>
/// <param name="proxies">Where the proxy endpoints are noted</param>
/// <param name="proxy">The server's own proxy configuration; null for no proxy</param>
/// <param name="unknownNamePasses">
/// Whether a destination name this server cannot resolve is left to the proxy (true for an address the owner stored) or refused
/// (false for a destination that came from elsewhere, such as a search result)
/// </param>
public sealed class PrivateDestinationGuardHandler(
    PrivateNetworkBlockingConnectCallback? guard, OperatorProxyEndpoints proxies, IWebProxy? proxy, bool unknownNamePasses = true)
    : DelegatingHandler
{
    private const string SynchronousSendRefused = "Synchronous sending is not supported: it would skip the destination check.";

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new NotSupportedException(SynchronousSendRefused);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (guard is not null && request.RequestUri is { IsAbsoluteUri: true } destination)
        {
            var proxyUri = ProxyFor(destination);
            if (proxyUri is not null)
            {
                await EnsureAllowedAsync(guard, destination, cancellationToken);
                proxies.Note(proxyUri.IdnHost, proxyUri.Port);
            }
            else if (proxies.Contains(destination.IdnHost, destination.Port))
            {
                await EnsureAllowedAsync(guard, destination, cancellationToken);
            }
        }

        return await base.SendAsync(request, cancellationToken);
    }

    private Uri? ProxyFor(Uri destination)
    {
        if (proxy is null || proxy.IsBypassed(destination))
        {
            return null;
        }

        var proxyUri = proxy.GetProxy(destination);
        return proxyUri is null || proxyUri == destination ? null : proxyUri;
    }

    private async Task EnsureAllowedAsync(
        PrivateNetworkBlockingConnectCallback guard, Uri destination, CancellationToken cancellationToken)
    {
        try
        {
            await guard.EnsureAllowedAsync(destination.IdnHost, destination.Port, unknownNamePasses, cancellationToken);
        }
        catch (PrivateNetworkAccessBlockedException exception)
        {
            throw new HttpRequestException(HttpRequestError.ConnectionError, exception.Message, exception);
        }
    }
}
