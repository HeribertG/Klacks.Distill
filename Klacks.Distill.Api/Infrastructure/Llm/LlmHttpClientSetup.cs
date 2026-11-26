// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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
}
