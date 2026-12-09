// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// Talks to the voice of the local speech service (Klacks.Stt) through the same named client as speech input (no redirects, no log
/// lines of its own). A sentence is one JSON POST (<c>input</c>, <c>voice</c>, <c>language</c>) with the configured key of the service, if any
/// (added by <see cref="LocalSttApiKeyHandler"/>), and never any browser header (the service refuses a request that carries an <c>Origin</c>), limited to
/// <see cref="SpeechSynthesisRules.SynthesizeTimeoutSeconds"/> seconds. The answer is read only up to
/// <see cref="SpeechSynthesisRules.MaxAudioBytes"/>: 429 is busy (with its Retry-After in seconds, at most
/// <see cref="SpeechRules.MaxRetryAfterSeconds"/>), 503 with the code of a missing model is voice not installed, any other error
/// status (a redirect included, it is not followed) is refused, a success that is no PCM mono 16-bit WAV or is too big is a bad answer,
/// and no answer (connection failure, break while reading, time out) is unreachable. The error body is read up to
/// <see cref="LocalTtsContract.MaxErrorBodyBytes"/> bytes and only for its error code. The models check is one GET of
/// <c>v1/models</c> limited to <see cref="SpeechSynthesisRules.ModelsTimeoutSeconds"/> seconds, answer read up to
/// <see cref="SpeechSynthesisRules.MaxModelsAnswerBytes"/>. A caller that cancels gets the cancellation, not a failure. Only the kind
/// or the exception type is logged: never the text, the audio, the address, the answer or an exception text.
/// </summary>
/// <param name="httpClientFactory">Supplies the client of the speech service</param>
/// <param name="logger">Receives the kind of a failure</param>
/// <param name="time">Times the limits of a call</param>
public sealed class LocalTtsClient(IHttpClientFactory httpClientFactory, ILogger<LocalTtsClient> logger, TimeProvider time) : ILocalTtsClient
{
    public async Task<SpeechSynthesisResult> SynthesizeAsync(
        string serviceUrl, string text, string voice, string language, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechSynthesisRules.SynthesizeTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalSttContract.HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(serviceUrl), LocalTtsContract.SpeechRoute))
            {
                Content = JsonContent.Create(new Dictionary<string, string>
                {
                    [LocalTtsContract.InputField] = text,
                    [LocalTtsContract.VoiceField] = voice,
                    [LocalTtsContract.LanguageField] = language,
                }),
            };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            var result = await ReadAnswerAsync(response, linked.Token);
            if (result.Failure is { } kind)
            {
                logger.LogInformation("The local voice refused a sentence ({Kind})", kind);
            }

            return result;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local voice did not answer a sentence ({ExceptionType})", exception.GetType().Name);
            return SpeechSynthesisResult.Failed(SpeechFailureKind.Unreachable);
        }
    }

    public async Task<SpeechFailureKind?> CheckVoiceInstalledAsync(string serviceUrl, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechSynthesisRules.ModelsTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalSttContract.HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(serviceUrl), LocalTtsContract.ModelsRoute));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            if (!response.IsSuccessStatusCode)
            {
                return SpeechFailureKind.Refused;
            }

            var body = await CappedContentReader.ReadAsync(response.Content, SpeechSynthesisRules.MaxModelsAnswerBytes, linked.Token);
            return body is null || !LocalSpeechModelList.TryReadIds(body, out var installed)
                ? SpeechFailureKind.BadAnswer
                : installed.Contains(LocalTtsContract.ModelId) ? null : SpeechFailureKind.VoiceNotInstalled;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local voice did not answer the models check ({ExceptionType})", exception.GetType().Name);
            return SpeechFailureKind.Unreachable;
        }
    }

    private static async Task<SpeechSynthesisResult> ReadAnswerAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return SpeechSynthesisResult.Failed(SpeechFailureKind.Busy, RetryAfterSeconds(response));
        }

        if (response.StatusCode == HttpStatusCode.ServiceUnavailable)
        {
            var errorBody = await CappedContentReader.ReadAsync(response.Content, LocalTtsContract.MaxErrorBodyBytes, cancellationToken);
            return SpeechSynthesisResult.Failed(
                errorBody is not null && HasErrorCode(errorBody, LocalTtsContract.ModelNotInstalledCode)
                    ? SpeechFailureKind.VoiceNotInstalled
                    : SpeechFailureKind.Refused);
        }

        if (!response.IsSuccessStatusCode)
        {
            return SpeechSynthesisResult.Failed(SpeechFailureKind.Refused);
        }

        var audio = await CappedContentReader.ReadAsync(response.Content, SpeechSynthesisRules.MaxAudioBytes, cancellationToken);
        return audio is not null && WavHeaderRule.IsPcmMono16Bit(audio)
            ? SpeechSynthesisResult.Synthesized(audio)
            : SpeechSynthesisResult.Failed(SpeechFailureKind.BadAnswer);
    }

    private static int? RetryAfterSeconds(HttpResponseMessage response) =>
        response.Headers.RetryAfter?.Delta is { } delta
            ? (int)Math.Clamp(delta.TotalSeconds, 0, SpeechRules.MaxRetryAfterSeconds)
            : null;

    private static bool HasErrorCode(byte[] body, string code)
    {
        try
        {
            using var document = JsonDocument.Parse(body.AsMemory(CappedContentReader.SkipBom(body)));
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(LocalTtsContract.ErrorProperty, out var error)
                && error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty(LocalTtsContract.CodeProperty, out var property)
                && property.ValueKind == JsonValueKind.String
                && string.Equals(property.GetString(), code, StringComparison.Ordinal);
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
