// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// Lists and installs the models of the local speech service (Klacks.Stt) through the same named client as speech input (no
/// redirects, no log lines of its own, the configured key added by <see cref="LocalSttApiKeyHandler"/>; installing needs the
/// service's own key). The list is one GET of <c>v1/models</c> limited to <see cref="SpeechModelInstallRules.ListTimeoutSeconds"/>
/// seconds, its answer read up to <see cref="SpeechModelInstallRules.MaxModelsAnswerBytes"/>. An installation is one POST of
/// <c>v1/models/{id}</c> without a body; the service answers only when the model is downloaded, checked and unpacked (200 when it
/// was there already, 201 when it is installed now), so the call may take <see cref="SpeechModelInstallRules.InstallTimeoutMinutes"/>
/// minutes; its body is never read. Any error status (a redirect included, it is not followed) is refused; no answer and a call
/// that takes too long are unreachable. A caller that cancels gets the cancellation, not a failure. Only the model id and the
/// exception type are logged, never the address, the key or an answer.
/// </summary>
/// <param name="httpClientFactory">Supplies the client of the speech service</param>
/// <param name="logger">Receives the kind of a failure</param>
/// <param name="time">Times the limits of a call</param>
public sealed class LocalSpeechModelsClient(
    IHttpClientFactory httpClientFactory, ILogger<LocalSpeechModelsClient> logger, TimeProvider time) : ILocalSpeechModelsClient
{
    public async Task<IReadOnlySet<string>?> ListInstalledAsync(string serviceUrl, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechModelInstallRules.ListTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalSttContract.HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(serviceUrl), LocalTtsContract.ModelsRoute));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("The local speech service refused the list of models ({StatusCode})", (int)response.StatusCode);
                return null;
            }

            var body = await CappedContentReader.ReadAsync(response.Content, SpeechModelInstallRules.MaxModelsAnswerBytes, linked.Token);
            return body is not null && LocalSpeechModelList.TryReadIds(body, out var ids) ? ids : null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local speech service did not list its models ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }

    public async Task<SpeechFailureKind?> InstallAsync(string serviceUrl, string modelId, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(SpeechModelInstallRules.InstallTimeoutMinutes), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalSttContract.HttpClientName);
            var route = LocalSttContract.ModelInstallRoutePrefix + Uri.EscapeDataString(modelId);
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(serviceUrl), route));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            if (response.IsSuccessStatusCode)
            {
                return null;
            }

            logger.LogWarning(
                "The local speech service refused to install the model {ModelId} ({StatusCode})", modelId, (int)response.StatusCode);
            return SpeechFailureKind.Refused;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation(
                "The local speech service did not answer the installation of the model {ModelId} ({ExceptionType})",
                modelId,
                exception.GetType().Name);
            return SpeechFailureKind.Unreachable;
        }
    }
}
