// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Records the body of every request and answers the first call with the first server-sent-events body, the second with the second,
/// and so on (the last one again when the bodies run out), each delivered in small byte chunks. Nothing leaves the machine.
/// </summary>
/// <param name="bodies">The complete event stream text of each call</param>
/// <param name="chunkSize">Largest number of bytes one read of an answer returns</param>
internal sealed class SequenceSseHttpMessageHandler(IReadOnlyList<string> bodies, int chunkSize) : HttpMessageHandler
{
    private const string EventStreamMediaType = "text/event-stream";

    internal List<string> Bodies { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var answer = bodies[Math.Min(Bodies.Count, bodies.Count - 1)];
        Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
        var content = new StreamContent(new ChunkedReadStream(answer, chunkSize));
        content.Headers.ContentType = new MediaTypeHeaderValue(EventStreamMediaType);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }
}
