// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// Talks to the local speech service (Klacks.Stt) through its named client (no redirects, no log lines of its own). A transcription is
/// one multipart POST (the audio as <c>file</c>, the <c>language</c>) with the access key as a bearer token when there is one, and
/// never any browser header (the service refuses a request that carries an <c>Origin</c>), limited to
/// <see cref="SpeechRules.TranscribeTimeoutSeconds"/> seconds. The answer is read only up to <see cref="SpeechRules.MaxServiceAnswerBytes"/>:
/// 429 is busy (with its Retry-After in seconds, at most <see cref="SecretRequestLimits.MaxRetryAfterSeconds"/>), any other error status
/// (a redirect included, it is not followed) is refused, a success whose body is no JSON object with a text is a bad answer, and no
/// answer (connection failure, break while reading, time out) is unreachable. The health check is one GET of <c>health</c> without a key
/// and without reading the body, limited to <see cref="SpeechRules.HealthTimeoutSeconds"/> seconds. A caller that cancels gets the
/// cancellation, not a failure. Only the kind of a failure is logged: never the audio, the key, the address, the answer or an exception text.
/// </summary>
/// <param name="httpClientFactory">Supplies the client of the speech service</param>
/// <param name="logger">Receives the kind of a failure</param>
/// <param name="time">Times the limits of a call</param>
public sealed class LocalSttClient(IHttpClientFactory httpClientFactory, ILogger<LocalSttClient> logger, TimeProvider time) : ILocalSttClient
{
    private const string AudioMediaType = SpeechRules.WavMediaType;
    private const int ReadBufferBytes = 8 * 1024;

    private static ReadOnlySpan<byte> Utf8Bom => [0xEF, 0xBB, 0xBF];

    public async Task<SpeechTranscriptionResult> TranscribeAsync(
        string serviceUrl, string? apiKey, byte[] wav, string language, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechRules.TranscribeTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalSttContract.HttpClientName);
            using var content = new MultipartFormDataContent();
            var audio = new ByteArrayContent(wav);
            audio.Headers.ContentType = new MediaTypeHeaderValue(AudioMediaType);
            content.Add(audio, LocalSttContract.FileField, LocalSttContract.FileName);
            content.Add(new StringContent(language), LocalSttContract.LanguageField);
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(serviceUrl), LocalSttContract.TranscriptionsRoute))
            {
                Content = content,
            };
            if (!string.IsNullOrEmpty(apiKey))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue(JwtBearerDefaults.AuthenticationScheme, apiKey);
            }

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            return await ReadAnswerAsync(response, linked.Token);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local speech service did not answer a transcription ({ExceptionType})", exception.GetType().Name);
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.Unreachable);
        }
    }

    public async Task<SpeechFailureKind?> CheckHealthAsync(string serviceUrl, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechRules.HealthTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalSttContract.HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(serviceUrl), LocalSttContract.HealthRoute));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            return response.IsSuccessStatusCode ? null : SpeechFailureKind.Refused;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local speech service did not answer the health check ({ExceptionType})", exception.GetType().Name);
            return SpeechFailureKind.Unreachable;
        }
    }

    private static async Task<SpeechTranscriptionResult> ReadAnswerAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.Busy, RetryAfterSeconds(response));
        }

        if (!response.IsSuccessStatusCode)
        {
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.Refused);
        }

        var body = await ReadCappedAsync(response.Content, cancellationToken);
        return body is not null && TryReadText(body, out var text)
            ? SpeechTranscriptionResult.Transcribed(text)
            : SpeechTranscriptionResult.Failed(SpeechFailureKind.BadAnswer);
    }

    private static int? RetryAfterSeconds(HttpResponseMessage response) =>
        response.Headers.RetryAfter?.Delta is { } delta
            ? (int)Math.Clamp(delta.TotalSeconds, 0, SecretRequestLimits.MaxRetryAfterSeconds)
            : null;

    private static async Task<byte[]?> ReadCappedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var collected = new MemoryStream();
        var buffer = new byte[ReadBufferBytes];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (collected.Length + read > SpeechRules.MaxServiceAnswerBytes)
            {
                return null;
            }

            collected.Write(buffer, 0, read);
        }

        return collected.ToArray();
    }

    private static bool TryReadText(byte[] body, out string text)
    {
        text = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(body.AsMemory(body.AsSpan().StartsWith(Utf8Bom) ? Utf8Bom.Length : 0));
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty(LocalSttContract.TextProperty, out var property)
                || property.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            text = property.GetString() ?? string.Empty;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
