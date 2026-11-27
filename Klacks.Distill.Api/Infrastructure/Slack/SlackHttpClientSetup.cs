// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// Registers the named HTTP client for Slack's Web API. Redirects are never followed (a redirect could carry the token to another
/// host), a request gives up after 30 seconds, and an answer larger than 8 MB is refused (a page of 999 conversations or 200 messages
/// stays far below it).
/// </summary>
public static class SlackHttpClientSetup
{
    public static IServiceCollection AddSlackHttpClient(this IServiceCollection services)
    {
        services.AddHttpClient(
                SlackApiConstants.HttpClientName,
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(SlackApiConstants.HttpTimeoutSeconds);
                    client.MaxResponseContentBufferSize = SlackApiConstants.MaxResponseBytes;
                })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        return services;
    }
}
