// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Stands in for the local speech service behind the HTTP client: copies every request (headers and the parts of a multipart body)
/// (a JSON body as text) before the client disposes its content, then answers what the test's function returns.
/// </summary>
/// <param name="respond">Builds the answer to one captured request; may throw or wait for the token</param>
internal sealed class FakeLocalSttService(Func<CapturedSttRequest, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    private readonly Lock _gate = new();
    private readonly List<CapturedSttRequest> _requests = [];

    internal IReadOnlyList<CapturedSttRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    internal void Clear()
    {
        lock (_gate)
        {
            _requests.Clear();
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var captured = await CaptureAsync(request, cancellationToken);
        lock (_gate)
        {
            _requests.Add(captured);
        }

        return await respond(captured, cancellationToken);
    }

    private static async Task<CapturedSttRequest> CaptureAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headerNames = request.Headers.Select(header => header.Key)
            .Concat(request.Content?.Headers.Select(header => header.Key) ?? [])
            .ToList();
        var contentType = request.Content?.Headers.ContentType?.ToString();
        var parts = new List<CapturedSttPart>();
        string? jsonBody = null;
        if (request.Content is not null && request.Content.Headers.ContentType?.MediaType == "application/json")
        {
            jsonBody = await request.Content.ReadAsStringAsync(cancellationToken);
        }

        if (request.Content is not null && request.Content.Headers.ContentType?.MediaType == "multipart/form-data")
        {
            var boundary = HeaderUtilities.RemoveQuotes(MediaTypeHeaderValue.Parse(contentType).Boundary).Value!;
            await using var body = await request.Content.ReadAsStreamAsync(cancellationToken);
            var reader = new MultipartReader(boundary, body);
            while (await reader.ReadNextSectionAsync(cancellationToken) is { } section)
            {
                var disposition = ContentDispositionHeaderValue.Parse(section.ContentDisposition);
                using var bytes = new MemoryStream();
                await section.Body.CopyToAsync(bytes, cancellationToken);
                parts.Add(new CapturedSttPart(
                    HeaderUtilities.RemoveQuotes(disposition.Name).Value!,
                    HeaderUtilities.RemoveQuotes(disposition.FileName).Value,
                    section.ContentType,
                    bytes.ToArray()));
            }
        }

        return new CapturedSttRequest(
            request.Method, request.RequestUri!, headerNames, request.Headers.Authorization?.ToString(), contentType, parts, jsonBody);
    }
}
