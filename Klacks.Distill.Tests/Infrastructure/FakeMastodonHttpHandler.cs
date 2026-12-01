// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Stands in for a Mastodon instance on a test host; nothing leaves the process. Per path it answers a queued answer first,
/// otherwise the scripted one, otherwise 404; it records every request. Safe for parallel callers.
/// </summary>
internal sealed class FakeMastodonHttpHandler : HttpMessageHandler
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Queue<FakeMastodonAnswer>> _queued = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<FakeMastodonRequest, FakeMastodonAnswer>> _scripts = new(StringComparer.Ordinal);
    private readonly List<FakeMastodonRequest> _requests = [];

    internal IReadOnlyList<FakeMastodonRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    internal IReadOnlyList<FakeMastodonRequest> RequestsFor(string path) => Requests.Where(request => request.Path == path).ToList();

    internal void On(string path, Func<FakeMastodonRequest, FakeMastodonAnswer> script)
    {
        lock (_gate)
        {
            _scripts[path] = script;
        }
    }

    internal void OnJson(string path, string json) => On(path, _ => FakeMastodonAnswer.Json(json));

    internal void Enqueue(string path, FakeMastodonAnswer answer)
    {
        lock (_gate)
        {
            if (!_queued.TryGetValue(path, out var queue))
            {
                queue = new Queue<FakeMastodonAnswer>();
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
        var path = uri.AbsolutePath.TrimStart('/');
        var recorded = new FakeMastodonRequest(
            request.Method, uri, path, query, body, request.Headers.Authorization?.Scheme, request.Headers.Authorization?.Parameter, headers);

        FakeMastodonAnswer answer;
        lock (_gate)
        {
            _requests.Add(recorded);
            answer = _queued.TryGetValue(path, out var queue) && queue.Count > 0
                ? queue.Dequeue()
                : _scripts.TryGetValue(path, out var script) ? script(recorded) : FakeMastodonAnswer.WithStatus(HttpStatusCode.NotFound);
        }

        var response = new HttpResponseMessage(answer.Status)
        {
            Content = answer.Content?.Invoke() ?? new StringContent(answer.Body, Encoding.UTF8, answer.MediaType),
        };
        if (answer.Content is not null)
        {
            response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(answer.MediaType);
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
