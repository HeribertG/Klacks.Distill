// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Records the body of every request and answers with a server-sent-events body that is delivered in small byte chunks. Nothing
/// leaves the machine: it is the stand-in for a model provider in the wire tests.
/// </summary>
/// <param name="body">The complete event stream text</param>
/// <param name="chunkSize">Largest number of bytes one read of the answer returns</param>
internal sealed class RecordingSseHttpMessageHandler(string body, int chunkSize) : HttpMessageHandler
{
    private const string EventStreamMediaType = "text/event-stream";

    internal List<string> Bodies { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
        var content = new StreamContent(new ChunkedReadStream(body, chunkSize));
        content.Headers.ContentType = new MediaTypeHeaderValue(EventStreamMediaType);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }
}
