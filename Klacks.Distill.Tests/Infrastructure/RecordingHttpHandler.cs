// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The last handler of a test pipeline: keeps the request it received and answers 200 without sending anything.
/// </summary>
internal sealed class RecordingHttpHandler : HttpMessageHandler
{
    public HttpRequestMessage? Seen { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Seen = request;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }
}
