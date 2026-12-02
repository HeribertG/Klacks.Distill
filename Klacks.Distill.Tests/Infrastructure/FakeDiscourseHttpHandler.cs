// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Stands in for a Discourse forum on a test host (the read routes); nothing leaves the process. Per path it answers a queued answer
/// first, otherwise the scripted one, otherwise 404; it records every request with its method, query, headers and body. Safe for
/// parallel callers.
/// </summary>
internal sealed class FakeDiscourseHttpHandler : HttpMessageHandler
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Queue<FakeHttpAnswer>> _queued = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<FakeHttpRequest, FakeHttpAnswer>> _scripts = new(StringComparer.Ordinal);
    private readonly List<FakeHttpRequest> _requests = [];

    internal IReadOnlyList<FakeHttpRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    internal IReadOnlyList<FakeHttpRequest> RequestsFor(string path) => Requests.Where(request => request.Path == path).ToList();

    internal void On(string path, Func<FakeHttpRequest, FakeHttpAnswer> script)
    {
        lock (_gate)
        {
            _scripts[path] = script;
        }
    }

    internal void OnJson(string path, string json) => On(path, _ => FakeHttpAnswer.Json(json));

    internal void Enqueue(string path, FakeHttpAnswer answer)
    {
        lock (_gate)
        {
            if (!_queued.TryGetValue(path, out var queue))
            {
                queue = new Queue<FakeHttpAnswer>();
                _queued[path] = queue;
            }

            queue.Enqueue(answer);
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var uri = request.RequestUri!;
        var query = QueryHelpers.ParseQuery(uri.Query).ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
        var headers = request.Headers.ToDictionary(pair => pair.Key, pair => string.Join(",", pair.Value), StringComparer.OrdinalIgnoreCase);
        if (request.Content is not null)
        {
            foreach (var header in request.Content.Headers)
            {
                headers[header.Key] = string.Join(",", header.Value);
            }
        }

        var path = uri.AbsolutePath.TrimStart('/');
        var recorded = new FakeHttpRequest(
            request.Method, uri, path, query, body, request.Headers.Authorization?.Scheme, request.Headers.Authorization?.Parameter, headers);

        FakeHttpAnswer answer;
        lock (_gate)
        {
            _requests.Add(recorded);
            answer = _queued.TryGetValue(path, out var queue) && queue.Count > 0
                ? queue.Dequeue()
                : _scripts.TryGetValue(path, out var script) ? script(recorded) : FakeHttpAnswer.WithStatus(HttpStatusCode.NotFound);
        }

        var response = new HttpResponseMessage(answer.Status)
        {
            Content = answer.Content?.Invoke() ?? new StringContent(answer.Body, Encoding.UTF8, answer.MediaType),
        };
        if (answer.Content is not null)
        {
            response.Content.Headers.ContentType = new MediaTypeHeaderValue(answer.MediaType);
        }

        foreach (var header in answer.Headers ?? new Dictionary<string, string>())
        {
            if (!response.Headers.TryAddWithoutValidation(header.Key, header.Value))
            {
                response.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        return response;
    }
}
