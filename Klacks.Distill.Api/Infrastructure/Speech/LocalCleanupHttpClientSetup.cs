// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// Registers the named HTTP client of the local cleanup service: no redirects (a redirect could carry the transcript to another host),
/// no proxy, no timeout of its own (every call is limited by its caller), and none of the client's own log lines. It has no key handler:
/// the cleanup service is local and needs no key, and the key of the speech service never goes to it.
/// </summary>
public static class LocalCleanupHttpClientSetup
{
    public static IServiceCollection AddLocalCleanupHttpClient(this IServiceCollection services)
    {
        services.AddHttpClient(LocalCleanupContract.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false })
            .RemoveAllLoggers();
        return services;
    }
}
