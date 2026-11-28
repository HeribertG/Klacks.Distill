// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Klacks.Distill.Api.Infrastructure.Llm;

/// <summary>
/// Registers the named HTTP client the LLM providers talk through. Redirects are never followed: a redirect could carry the
/// provider key header and the mail text to another host.
/// </summary>
public static class LlmHttpClientSetup
{
    public static IServiceCollection AddLlmHttpClient(this IServiceCollection services)
    {
        services.AddHttpClient(
                LlmProviderFactory.HttpClientName,
                client => client.Timeout = TimeSpan.FromMinutes(LlmProviderFactory.HttpTimeoutMinutes))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        return services;
    }

    /// <summary>
    /// The client of the provider discovery: no redirects, every connection to a private, loopback, link-local or reserved address
    /// refused (<see cref="PrivateNetworkBlockingConnectCallback"/>), at most 5 seconds, at most 64 KB of answer.
    /// </summary>
    public static IServiceCollection AddLlmDiscoveryHttpClient(this IServiceCollection services)
    {
        services.TryAddSingleton<IHostAddressResolver, DnsHostAddressResolver>();
        services.AddHttpClient(
                ProviderConnectivityProbe.HttpClientName,
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(ProviderConnectivityProbe.TimeoutSeconds);
                    client.MaxResponseContentBufferSize = ProviderConnectivityProbe.MaxAnswerBytes;
                })
            .ConfigurePrimaryHttpMessageHandler(provider =>
            {
                var callback = new PrivateNetworkBlockingConnectCallback(provider.GetRequiredService<IHostAddressResolver>());
                return new SocketsHttpHandler { AllowAutoRedirect = false, ConnectCallback = callback.ConnectAsync };
            });
        return services;
    }
}
