// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Answers every request with a server-sent-events body that is delivered in small byte chunks.
/// </summary>
/// <param name="body">The complete event stream text</param>
/// <param name="chunkSize">Largest number of bytes one read of the answer returns</param>
internal sealed class ChunkedSseHttpMessageHandler(string body, int chunkSize) : HttpMessageHandler
{
    private const string EventStreamMediaType = "text/event-stream";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var content = new StreamContent(new ChunkedReadStream(body, chunkSize));
        content.Headers.ContentType = new MediaTypeHeaderValue(EventStreamMediaType);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }
}
