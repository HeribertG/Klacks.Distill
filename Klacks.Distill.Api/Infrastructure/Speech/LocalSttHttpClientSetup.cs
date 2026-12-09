// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// Registers the named HTTP client of the local speech service. Redirects are never followed (a redirect could carry the access key
/// and the audio to another host); the client has no timeout of its own, because every call is limited by its own time source (30
/// seconds to transcribe, 5 to check health, up to 45 minutes to install a model, see
/// <c>SpeechModelInstallRules.InstallTimeoutMinutes</c>); the client's own log lines are removed, because they would name the headers of the
/// request (its length among them). Private and loopback addresses are NOT blocked: the speech service is the owner's own machine. A
/// configured key of the service is added by <see cref="LocalSttApiKeyHandler"/>.
/// </summary>
public static class LocalSttHttpClientSetup
{
    public static IServiceCollection AddLocalSttHttpClient(this IServiceCollection services)
    {
        services.AddTransient<LocalSttApiKeyHandler>();
        services.AddHttpClient(LocalSttContract.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .AddHttpMessageHandler<LocalSttApiKeyHandler>()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false })
            .RemoveAllLoggers();
        return services;
    }
}
