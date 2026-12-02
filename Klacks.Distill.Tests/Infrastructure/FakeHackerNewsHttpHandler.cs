// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Stands in for the Hacker News API; nothing leaves the process. It answers the user and item paths from in-memory JSON and a JSON
/// <c>null</c> for anything it does not know (as the real API does), lets a test replace the answer of one path or make it throw, and
/// records every request. Any other path answers 404. Safe for parallel callers.
/// </summary>
internal sealed class FakeHackerNewsHttpHandler : HttpMessageHandler
{
    internal const string ApiHost = "hacker-news.firebaseio.com";

    private const string UserPrefix = "v0/user/";
    private const string ItemPrefix = "v0/item/";
    private const string JsonSuffix = ".json";
    private const string JsonNull = "null";

    private readonly Lock _gate = new();
    private readonly Dictionary<string, string> _users = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _items = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<FakeMastodonAnswer>> _answers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Exception> _failures = new(StringComparer.Ordinal);
    private readonly List<FakeMastodonRequest> _requests = [];

    internal Func<FakeMastodonRequest, CancellationToken, Task>? BeforeAnswer { get; set; }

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

    internal IReadOnlyList<string> Paths => Requests.Select(request => request.Path).ToList();

    internal static string UserPath(string name) => UserPrefix + name + JsonSuffix;

    internal static string ItemPath(string id) => ItemPrefix + id + JsonSuffix;

    internal void SetUser(string name, string json)
    {
        lock (_gate)
        {
            _users[name] = json;
        }
    }

    internal void SetItem(string id, string json)
    {
        lock (_gate)
        {
            _items[id] = json;
        }
    }

    internal void RemoveItem(string id)
    {
        lock (_gate)
        {
            _items.Remove(id);
        }
    }

    internal void Answer(string path, FakeMastodonAnswer answer) => Answer(path, () => answer);

    internal void Answer(string path, Func<FakeMastodonAnswer> answer)
    {
        lock (_gate)
        {
            _answers[path] = answer;
        }
    }

    internal void Fail(string path, Exception exception)
    {
        lock (_gate)
        {
            _failures[path] = exception;
        }
    }

    internal void ClearRequests()
    {
        lock (_gate)
        {
            _requests.Clear();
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
        lock (_gate)
        {
            _requests.Add(recorded);
        }

        if (BeforeAnswer is { } before)
        {
            await before(recorded, cancellationToken);
        }

        FakeMastodonAnswer answer;
        lock (_gate)
        {
            if (_failures.TryGetValue(path, out var failure))
            {
                throw failure;
            }

            answer = _answers.TryGetValue(path, out var scripted) ? scripted() : Default(path);
        }

        var response = new HttpResponseMessage(answer.Status)
        {
            Content = answer.Content?.Invoke() ?? new StringContent(answer.Body, Encoding.UTF8, answer.MediaType),
        };
        foreach (var header in answer.Headers ?? new Dictionary<string, string>())
        {
            if (!response.Headers.TryAddWithoutValidation(header.Key, header.Value))
            {
                response.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        return response;
    }

    private FakeMastodonAnswer Default(string path)
    {
        if (!path.EndsWith(JsonSuffix, StringComparison.Ordinal))
        {
            return FakeMastodonAnswer.WithStatus(HttpStatusCode.NotFound);
        }

        var key = path[..^JsonSuffix.Length];
        if (key.StartsWith(UserPrefix, StringComparison.Ordinal))
        {
            return FakeMastodonAnswer.Json(_users.GetValueOrDefault(key[UserPrefix.Length..], JsonNull));
        }

        return key.StartsWith(ItemPrefix, StringComparison.Ordinal)
            ? FakeMastodonAnswer.Json(_items.GetValueOrDefault(key[ItemPrefix.Length..], JsonNull))
            : FakeMastodonAnswer.WithStatus(HttpStatusCode.NotFound);
    }
}
