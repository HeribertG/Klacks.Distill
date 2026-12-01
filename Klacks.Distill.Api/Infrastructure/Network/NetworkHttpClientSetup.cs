// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// Registers a named HTTP client for a network source that connects to a host the owner typed (a Mastodon instance, later a Bluesky
/// server). Redirects are never followed (a redirect could carry the token to another host), no cookie jar is kept, and no system
/// proxy is used (with a proxy the connect callback would check the proxy's address and not the instance's, so a setup that needs a
/// proxy is refused by design). Every connection to a private, loopback, link-local or reserved address is refused at connect time
/// (<see cref="PrivateNetworkBlockingConnectCallback"/>, which also catches a name that resolves differently later). A request gives
/// up after the timeout, the buffered answer is capped, and the client's own log lines are removed, because the request address
/// carries ids.
/// </summary>
public static class NetworkHttpClientSetup
{
    /// <param name="services">The service collection</param>
    /// <param name="name">The name of the client</param>
    /// <param name="timeoutSeconds">Seconds after which a request gives up</param>
    /// <param name="maxResponseBytes">The most an answer may buffer</param>
    public static IServiceCollection AddNetworkHttpClient(
        this IServiceCollection services, string name, int timeoutSeconds, long maxResponseBytes)
    {
        services.TryAddSingleton<IHostAddressResolver, DnsHostAddressResolver>();
        services.AddHttpClient(
                name,
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
                    client.MaxResponseContentBufferSize = maxResponseBytes;
                })
            .ConfigurePrimaryHttpMessageHandler(provider =>
            {
                var callback = new PrivateNetworkBlockingConnectCallback(provider.GetRequiredService<IHostAddressResolver>());
                return new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    UseCookies = false,
                    UseProxy = false,
                    ConnectCallback = callback.ConnectAsync,
                };
            })
            .RemoveAllLoggers();
        return services;
    }
}
