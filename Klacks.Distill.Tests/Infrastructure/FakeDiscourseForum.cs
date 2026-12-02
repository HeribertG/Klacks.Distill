// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// An in-memory Discourse forum for the reader tests: notifications served newest id first with the asked offset and limit (as
/// <c>created_at DESC</c> with growing ids, U1), and posts by id (a post without an entry answers 404). Answers per path can be
/// overridden through <see cref="Handler"/>. Records every request.
/// </summary>
internal sealed class FakeDiscourseForum : IDisposable
{
    internal const string ListPath = "notifications.json";

    private readonly Lock _gate = new();
    private readonly List<JsonObject> _notifications = [];

    internal FakeDiscourseForum()
    {
        Handler.On(ListPath, Answer);
    }

    internal FakeDiscourseHttpHandler Handler { get; } = new();

    internal IReadOnlyList<FakeHttpRequest> ListRequests => Handler.RequestsFor(ListPath);

    internal IReadOnlyList<FakeHttpRequest> PostRequests => Handler.Requests.Where(request => request.Path.StartsWith("posts/", StringComparison.Ordinal)).ToList();

    internal void Add(JsonObject notification)
    {
        lock (_gate)
        {
            _notifications.Add(notification);
        }
    }

    internal void AddPost(long id, string? userName = "alice", string? raw = "Hello owner") =>
        Handler.OnJson(PostPath(id), DiscourseTestJson.Post(id, userName, raw));

    internal static string PostPath(long id) => $"posts/{id.ToString(CultureInfo.InvariantCulture)}.json";

    internal FakeHttpAnswer Answer(FakeHttpRequest request)
    {
        var offset = int.Parse(request.Query.GetValueOrDefault("offset", "0"), CultureInfo.InvariantCulture);
        var limit = int.Parse(request.Query["limit"], CultureInfo.InvariantCulture);
        List<JsonObject> page;
        lock (_gate)
        {
            page = _notifications.OrderByDescending(node => node["id"]!.GetValue<long>()).Skip(offset).Take(limit).ToList();
        }

        return FakeHttpAnswer.Json(DiscourseTestJson.List([.. page]));
    }

    internal static FakeHttpAnswer Status(HttpStatusCode status, string? body = null) =>
        body is null ? FakeHttpAnswer.WithStatus(status) : new FakeHttpAnswer(status, body);

    public void Dispose() => Handler.Dispose();
}
