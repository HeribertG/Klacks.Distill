// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Stands in for Slack's Web API. Per Slack method it answers a queued answer first, otherwise the scripted answer, otherwise
/// <c>unknown_method</c>; it records every request. Safe for parallel callers.
/// </summary>
internal sealed class FakeSlackHttpHandler : HttpMessageHandler
{
    private const string ApiPathPrefix = "/api/";
    private const string UnknownMethodError = "unknown_method";

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Queue<FakeSlackAnswer>> _queued = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<FakeSlackRequest, FakeSlackAnswer>> _scripts = new(StringComparer.Ordinal);
    private readonly List<FakeSlackRequest> _requests = [];

    internal IReadOnlyList<FakeSlackRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    internal IReadOnlyList<FakeSlackRequest> RequestsFor(string method) => Requests.Where(request => request.Method == method).ToList();

    internal void On(string method, Func<FakeSlackRequest, FakeSlackAnswer> script)
    {
        lock (_gate)
        {
            _scripts[method] = script;
        }
    }

    internal void OnJson(string method, string json) => On(method, _ => FakeSlackAnswer.Json(json));

    internal void Enqueue(string method, FakeSlackAnswer answer)
    {
        lock (_gate)
        {
            if (!_queued.TryGetValue(method, out var queue))
            {
                queue = new Queue<FakeSlackAnswer>();
                _queued[method] = queue;
            }

            queue.Enqueue(answer);
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var form = QueryHelpers.ParseQuery(body).ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
        var uri = request.RequestUri!;
        var method = uri.AbsolutePath.StartsWith(ApiPathPrefix, StringComparison.Ordinal) ? uri.AbsolutePath[ApiPathPrefix.Length..] : uri.AbsolutePath;
        var recorded = new FakeSlackRequest(
            request.Method, uri, method, form, body, request.Headers.Authorization?.Scheme, request.Headers.Authorization?.Parameter);

        FakeSlackAnswer answer;
        lock (_gate)
        {
            _requests.Add(recorded);
            answer = _queued.TryGetValue(method, out var queue) && queue.Count > 0
                ? queue.Dequeue()
                : _scripts.TryGetValue(method, out var script) ? script(recorded) : FakeSlackAnswer.Error(UnknownMethodError);
        }

        var response = new HttpResponseMessage(answer.Status)
        {
            Content = new StringContent(answer.Body, Encoding.UTF8, MediaTypeNames.Application.Json),
        };
        if (answer.RetryAfterSeconds is { } seconds)
        {
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(seconds));
        }

        return response;
    }
}
