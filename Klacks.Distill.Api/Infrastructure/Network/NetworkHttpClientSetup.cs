// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Mime;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// Registers a named HTTP client for a network source that connects to a host the owner typed (a Mastodon instance, later a Bluesky
/// server). Redirects are never followed (a redirect could carry the token to another host), no cookie jar is kept, and no system
/// proxy is used (with a proxy the connect callback would check the proxy's address and not the instance's, so a setup that needs a
/// proxy is refused by design). Every connection to a private, loopback, link-local or reserved address is refused at connect time
/// (<see cref="PrivateNetworkBlockingConnectCallback"/>, which also catches a name that resolves differently later). A request gives
/// up after the timeout and sends the options' fixed user agent and a JSON <c>Accept</c> header by default; the answer body is capped
/// by <see cref="BoundedJsonResponse"/> (it reads with <c>ResponseHeadersRead</c>, where the client's buffer limit has no effect; the
/// buffer limit is still set for any read that waits for the whole answer). The
/// options are registered as a keyed singleton under the client's name. The client's own log lines are removed, because the request
/// address carries ids. Every request through the client also passes <see cref="ReadOnlyRequestGuardHandler"/>, so no other code that
/// asks for the named client can send a write, reach a path outside the allow-list or a host its host predicate refuses.
/// <see cref="AddGuardedNetworkHttpClient"/> registers the same hardened client with a guard of the caller's choice instead (a client
/// whose fixed routes the read-only guard cannot express, such as a sign-in flow that must send a JSON body).
/// </summary>
public static class NetworkHttpClientSetup
{
    /// <param name="services">The service collection</param>
    /// <param name="name">The name of the client</param>
    /// <param name="options">The timeout, answer limits and user agent of the client</param>
    /// <param name="allowList">The method, paths and hosts every request through this client must match</param>
    /// <param name="allowedQueryKeys">The query keys a request through this client may carry</param>
    public static IServiceCollection AddNetworkHttpClient(
        this IServiceCollection services, string name, NetworkClientOptions options, ReadOnlyHttpAllowList allowList,
        IReadOnlySet<string> allowedQueryKeys) =>
        services.AddGuardedNetworkHttpClient(name, options, () => new ReadOnlyRequestGuardHandler(allowList, allowedQueryKeys));

    /// <summary>
    /// Registers the hardened named client (no redirect, no cookies, no proxy, private addresses refused at connect time, fixed
    /// default headers, no client log lines, options as keyed singleton) with <paramref name="guard"/> as the first handler every
    /// request passes.
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <param name="name">The name of the client</param>
    /// <param name="options">The timeout, answer limits and user agent of the client</param>
    /// <param name="guard">Creates the guard handler that checks every request before it leaves</param>
    public static IServiceCollection AddGuardedNetworkHttpClient(
        this IServiceCollection services, string name, NetworkClientOptions options, Func<DelegatingHandler> guard)
    {
        services.TryAddSingleton<IHostAddressResolver, DnsHostAddressResolver>();
        services.AddKeyedSingleton(name, options);
        services.AddHttpClient(
                name,
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
                    client.MaxResponseContentBufferSize = options.MaxResponseBytes;
                    ApplyDefaultHeaders(client, options);
                })
            .AddHttpMessageHandler(guard)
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

    /// <summary>
    /// Sets the only source of the fixed user agent and the JSON <c>Accept</c> header of a web-source client: its default headers.
    /// </summary>
    /// <param name="client">The client to configure</param>
    /// <param name="options">The options holding the user agent</param>
    internal static void ApplyDefaultHeaders(HttpClient client, NetworkClientOptions options)
    {
        client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd(MediaTypeNames.Application.Json);
    }
}
