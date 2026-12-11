// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Llm;

/// <summary>
/// Registers the named HTTP clients the LLM providers talk through. Redirects are never followed: a redirect could carry the
/// provider key header and the mail text to another host. In the internet mode the three clients that call the endpoint the owner
/// stored (model calls, model update, provider web search) refuse a connection to a private, loopback, link-local or reserved
/// address at connect time (<see cref="PrivateNetworkBlockingConnectCallback"/>, so a stored address cannot be used to reach the
/// server's own network), unless the owner approved that address (<see cref="IPrivateDestinationApprovals"/>). They follow the
/// server's own proxy configuration (<see cref="IOutboundProxySource"/>): a request that goes through a proxy is checked before it is
/// sent, as far as this server can see the destination (<see cref="PrivateDestinationGuardHandler"/>), because the proxy, not
/// Distill, connects to it. A connection of these clients is reused for at most two minutes
/// (<see cref="PooledConnectionMinutes"/>), so a removed approval stops requests on an open connection after that time at the
/// latest, however long a caller keeps its client. The local mode connects as before, so a model on the own computer or in the
/// own network (Ollama) works there. The discovery client never reaches a private address, approved or not: its destinations come
/// from the built-in catalog and from a web search, never from the owner. In the internet mode its destination behind a proxy is checked too.
/// </summary>
public static class LlmHttpClientSetup
{
    private const int PooledConnectionMinutes = 2;

    public static IServiceCollection AddLlmHttpClient(this IServiceCollection services)
    {
        services.AddStoredEndpointGuard().AddHttpClient(
                LlmProviderFactory.HttpClientName,
                client => client.Timeout = TimeSpan.FromMinutes(LlmProviderFactory.HttpTimeoutMinutes))
            .ConfigurePrimaryHttpMessageHandler(StoredEndpointHandler)
            .AddHttpMessageHandler(DestinationGuardHandler);
        return services;
    }

    /// <summary>
    /// The client of the model update: no redirects (a redirect could carry the key header to another host), at most 4 MB of buffered
    /// answer, at most 30 seconds, and the observer that lets a model test be classified by status.
    /// </summary>
    public static IServiceCollection AddLlmSyncHttpClient(this IServiceCollection services)
    {
        services.AddStoredEndpointGuard().AddHttpClient(
                LlmModelEndpointClient.HttpClientName,
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(LlmModelEndpointClient.ListTimeoutSeconds);
                    client.MaxResponseContentBufferSize = LlmModelEndpointClient.MaxListBytes;
                })
            .ConfigurePrimaryHttpMessageHandler(StoredEndpointHandler)
            .AddHttpMessageHandler(() => new ResponseObservingHandler())
            .AddHttpMessageHandler(DestinationGuardHandler);
        return services;
    }

    /// <summary>
    /// The client of the provider web search: no redirects (a redirect could carry the key header to another host), at most 4 MB of
    /// buffered answer and at most 60 seconds. It calls only the endpoint the owner stored.
    /// </summary>
    public static IServiceCollection AddLlmWebSearchHttpClient(this IServiceCollection services)
    {
        services.AddStoredEndpointGuard().AddHttpClient(
                ProviderWebSearchClient.HttpClientName,
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(WebSearchLimits.TimeoutSeconds);
                    client.MaxResponseContentBufferSize = ProviderWebSearchClient.MaxAnswerBytes;
                })
            .ConfigurePrimaryHttpMessageHandler(StoredEndpointHandler)
            .AddHttpMessageHandler(DestinationGuardHandler);
        return services;
    }

    /// <summary>
    /// The client of the provider discovery: no redirects, every connection to a private, loopback, link-local or reserved address
    /// refused (<see cref="PrivateNetworkBlockingConnectCallback"/>, in both modes and whatever the owner approved), at most 5
    /// seconds, at most 64 KB of answer. It follows the machine's proxy configuration. In the internet mode a destination behind
    /// the proxy is checked before the request is sent, one this server cannot resolve is refused, and the proxy itself may have
    /// a private address; in the local mode the proxy path is as it was (the destination behind a proxy is not looked up, and a
    /// proxy with a private address is refused at connect time). In the internet mode a public address of the server's own
    /// interfaces is refused as well.
    /// </summary>
    public static IServiceCollection AddLlmDiscoveryHttpClient(this IServiceCollection services)
    {
        services.AddStoredEndpointGuard().AddHttpClient(
                ProviderConnectivityProbe.HttpClientName,
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(ProviderConnectivityProbe.TimeoutSeconds);
                    client.MaxResponseContentBufferSize = ProviderConnectivityProbe.MaxAnswerBytes;
                })
            .ConfigurePrimaryHttpMessageHandler(provider =>
            {
                var proxy = provider.GetRequiredService<IOutboundProxySource>().Proxy;
                return new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    UseProxy = proxy is not null,
                    Proxy = proxy,
                    ConnectCallback = DiscoveryGuard(provider).ConnectAsync,
                };
            })
            .AddHttpMessageHandler(provider => new PrivateDestinationGuardHandler(
                IsInternet(provider) ? DiscoveryGuard(provider) : null,
                provider.GetRequiredService<OperatorProxyEndpoints>(),
                provider.GetRequiredService<IOutboundProxySource>().Proxy,
                unknownNamePasses: false));
        return services;
    }

    private static PrivateNetworkBlockingConnectCallback DiscoveryGuard(IServiceProvider provider) =>
        new(
            provider.GetRequiredService<IHostAddressResolver>(),
            provider.GetRequiredService<OperatorProxyEndpoints>(),
            IsInternet(provider) ? provider.GetRequiredService<ILocalAddressSource>() : null);

    private static IServiceCollection AddStoredEndpointGuard(this IServiceCollection services)
    {
        services.AddOptions();
        services.TryAddSingleton<IHostAddressResolver, DnsHostAddressResolver>();
        services.TryAddSingleton<IOutboundProxySource, SystemOutboundProxySource>();
        services.TryAddSingleton<OperatorProxyEndpoints>();
        return services;
    }

    private static SocketsHttpHandler StoredEndpointHandler(IServiceProvider provider)
    {
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false };
        if (IsInternet(provider))
        {
            var proxy = provider.GetRequiredService<IOutboundProxySource>().Proxy;
            handler.UseProxy = proxy is not null;
            handler.Proxy = proxy;
            handler.ConnectCallback = ConnectGuard(provider).ConnectAsync;
            handler.PooledConnectionLifetime = TimeSpan.FromMinutes(PooledConnectionMinutes);
        }

        return handler;
    }

    private static PrivateDestinationGuardHandler DestinationGuardHandler(IServiceProvider provider) =>
        new(
            IsInternet(provider) ? ConnectGuard(provider) : null,
            provider.GetRequiredService<OperatorProxyEndpoints>(),
            provider.GetRequiredService<IOutboundProxySource>().Proxy);

    private static bool IsInternet(IServiceProvider provider) =>
        provider.GetRequiredService<IOptions<DeploymentOptions>>().Value.IsInternet;

    private static PrivateNetworkBlockingConnectCallback ConnectGuard(IServiceProvider provider) =>
        new(
            provider.GetRequiredService<IHostAddressResolver>(),
            provider.GetRequiredService<IPrivateDestinationApprovals>(),
            provider.GetRequiredService<OperatorProxyEndpoints>());
}
