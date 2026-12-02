// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Mime;
using System.Text.Json;

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The shared bounded JSON transport of the web-source clients. It sends one request the client built (adding the JSON
/// <c>Accept</c> header and the options' fixed user agent when the request has none) and turns the answer into a
/// <see cref="NetworkReply"/>: ok (a 200 with a JSON body, a JSON <c>null</c> included), rate limited (429, with the numeric
/// <c>Retry-After</c>, at most <see cref="MaxRetryAfterSeconds"/>), sign-in required (401), forbidden (403), gone (404, only when the caller asks for it), too large (a body over
/// <see cref="NetworkClientOptions.MaxResponseBytes"/>, declared or read, or valid JSON nested deeper than
/// <see cref="NetworkClientOptions.MaxJsonDepth"/>), or failed (any other status, a redirect, a network failure, a timeout, a
/// non-JSON or unreadable answer). The timeout of the client also bounds the reading of the body, so a server that stalls in the
/// middle of an answer ends as a failure. A failure is a result, never an exception; only a cancellation by the caller propagates. A
/// 200 whose <see cref="NetworkClientOptions.RateLimitRemainingHeader"/> is 0 is used and marked as the last allowed call; without
/// that header option nothing is ever marked.
/// </summary>
internal static class BoundedJsonResponse
{
    internal const int MaxRetryAfterSeconds = 3600;

    private const int ReadChunkBytes = 8192;

    /// <param name="client">The named client the request goes through</param>
    /// <param name="request">The request the client built; this method sends it once</param>
    /// <param name="notFoundIsGone">True when a 404 means the requested item is gone, false when it is a failure</param>
    /// <param name="options">The limits and headers of the client</param>
    /// <param name="cancellationToken">Cancels the call</param>
    internal static async Task<NetworkReply> SendAsync(
        HttpClient client, HttpRequestMessage request, bool notFoundIsGone, NetworkClientOptions options,
        CancellationToken cancellationToken)
    {
        if (request.Headers.Accept.Count == 0)
        {
            request.Headers.Accept.ParseAdd(MediaTypeNames.Application.Json);
        }

        if (request.Headers.UserAgent.Count == 0)
        {
            request.Headers.UserAgent.ParseAdd(options.UserAgent);
        }

        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            using var bodyLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            bodyLimit.CancelAfter(client.Timeout);
            return await ReadAsync(response, notFoundIsGone, options, bodyLimit.Token);
        }
        catch (Exception exception) when (!(exception is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            return NetworkReply.Failure(NetworkCallKind.Failed, exception.GetType().Name);
        }
    }

    private static async Task<NetworkReply> ReadAsync(
        HttpResponseMessage response, bool notFoundIsGone, NetworkClientOptions options, CancellationToken cancellationToken)
    {
        var status = response.StatusCode;
        if (status is >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest)
        {
            return NetworkReply.Failure(NetworkCallKind.Failed);
        }

        switch (status)
        {
            case HttpStatusCode.OK:
                break;
            case HttpStatusCode.Unauthorized:
                return NetworkReply.Failure(NetworkCallKind.SignInRequired);
            case HttpStatusCode.Forbidden:
                return NetworkReply.Failure(NetworkCallKind.Forbidden);
            case HttpStatusCode.TooManyRequests:
                return NetworkReply.Failure(NetworkCallKind.RateLimited, retryAfterSeconds: RetryAfterOf(response));
            case HttpStatusCode.NotFound when notFoundIsGone:
                return NetworkReply.Failure(NetworkCallKind.Gone);
            default:
                return NetworkReply.Failure(NetworkCallKind.Failed);
        }

        if (!string.Equals(response.Content.Headers.ContentType?.MediaType, MediaTypeNames.Application.Json, StringComparison.OrdinalIgnoreCase))
        {
            return NetworkReply.Failure(NetworkCallKind.Failed);
        }

        if (response.Content.Headers.ContentLength > options.MaxResponseBytes)
        {
            return NetworkReply.Failure(NetworkCallKind.TooLarge);
        }

        await using var buffer = await ReadBoundedAsync(response, options.MaxResponseBytes, cancellationToken);
        if (buffer is null)
        {
            return NetworkReply.Failure(NetworkCallKind.TooLarge);
        }

        try
        {
            var body = await JsonDocument.ParseAsync(
                buffer, new JsonDocumentOptions { MaxDepth = options.MaxJsonDepth }, cancellationToken);
            return NetworkReply.Success(body, LimitReachedOf(response, options.RateLimitRemainingHeader));
        }
        catch (JsonException) when (IsValidJson(buffer))
        {
            return NetworkReply.Failure(NetworkCallKind.TooLarge);
        }
    }

    private static bool IsValidJson(MemoryStream buffer)
    {
        if (!buffer.TryGetBuffer(out var segment))
        {
            return false;
        }

        var reader = new Utf8JsonReader(segment, new JsonReaderOptions { MaxDepth = int.MaxValue });
        try
        {
            while (reader.Read())
            {
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static async Task<MemoryStream?> ReadBoundedAsync(
        HttpResponseMessage response, long maxResponseBytes, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxResponseBytes)
            {
                await buffer.DisposeAsync();
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        buffer.Position = 0;
        return buffer;
    }

    private static bool LimitReachedOf(HttpResponseMessage response, string? remainingHeader) =>
        remainingHeader is not null
        && response.Headers.TryGetValues(remainingHeader, out var values)
        && int.TryParse(values.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var remaining)
        && remaining == 0;

    private static int? RetryAfterOf(HttpResponseMessage response) =>
        response.Headers.RetryAfter?.Delta is { } delta ? (int)Math.Min(Math.Ceiling(delta.TotalSeconds), MaxRetryAfterSeconds) : null;
}
