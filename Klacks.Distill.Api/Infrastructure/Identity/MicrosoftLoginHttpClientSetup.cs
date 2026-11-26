// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Identity;

/// <summary>
/// Registers the named HTTP client for Microsoft's identity platform. Redirects are never followed (a redirect could carry a refresh
/// token or a device code to another host), a request gives up after 30 seconds, and an answer larger than 64 KB is refused.
/// </summary>
public static class MicrosoftLoginHttpClientSetup
{
    public static IServiceCollection AddMicrosoftLoginHttpClient(this IServiceCollection services)
    {
        services.AddHttpClient(
                MicrosoftIdentityConstants.HttpClientName,
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(MicrosoftIdentityConstants.HttpTimeoutSeconds);
                    client.MaxResponseContentBufferSize = MicrosoftIdentityConstants.MaxResponseBytes;
                })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        return services;
    }
}
