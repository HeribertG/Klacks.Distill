// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Sits in front of the real handler of a named HTTP client and records the method and address of every request that leaves the
/// application through any client registered in the test host. A request for which <paramref name="shortCircuit"/> returns an answer
/// is answered here and never leaves the process.
/// </summary>
/// <param name="sink">Receives the method and address of every request, in order</param>
/// <param name="shortCircuit">Answers a request without sending it; null or a null answer lets it through</param>
internal sealed class OutboundRecordingHandler(
    ConcurrentQueue<(HttpMethod Method, Uri Uri)> sink, Func<HttpRequestMessage, HttpResponseMessage?>? shortCircuit = null) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        sink.Enqueue((request.Method, request.RequestUri!));
        var answer = shortCircuit?.Invoke(request);
        return answer is not null ? Task.FromResult(answer) : base.SendAsync(request, cancellationToken);
    }
}
