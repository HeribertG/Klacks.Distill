// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// Registers the named HTTP client of the owner's notification bot. The client has its own handler: redirects are never followed (a
/// redirect could carry the token elsewhere), no cookie jar is kept, no system proxy is used (with a proxy the connect callback
/// would check the proxy's address), and every connection to a private, loopback, link-local or reserved address is refused at
/// connect time (<see cref="PrivateNetworkBlockingConnectCallback"/>). A request gives up after
/// <see cref="TelegramBotApiContract.SendTimeoutSeconds"/> seconds. The client's own log lines are removed, because the address
/// carries the bot token. Every request also passes <see cref="TelegramBotRequestGuardHandler"/>.
/// </summary>
public static class TelegramBotHttpClientSetup
{
    /// <param name="services">The service collection</param>
    public static IServiceCollection AddTelegramBotHttpClient(this IServiceCollection services)
    {
        services.TryAddSingleton<IHostAddressResolver, DnsHostAddressResolver>();
        services.AddHttpClient(
                TelegramBotApiContract.HttpClientName,
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(TelegramBotApiContract.SendTimeoutSeconds);
                    client.MaxResponseContentBufferSize = TelegramBotApiContract.MaxUpdatesResponseBytes;
                })
            .AddHttpMessageHandler(() => new TelegramBotRequestGuardHandler())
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
