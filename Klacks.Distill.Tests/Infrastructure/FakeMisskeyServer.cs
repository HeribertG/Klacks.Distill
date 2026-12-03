// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// A Misskey server in memory on top of <see cref="FakeMisskeyHttpHandler"/>: it pages the addressed notifications it holds by the
/// <c>sinceId</c>, <c>untilId</c> and <c>limit</c> of each list body, like the server does (F3): with <c>sinceId</c> alone oldest
/// first when <see cref="Ascending"/> is true (current Misskey), otherwise always newest first (Misskey 13.14), and answers the chat
/// history with the messages it holds. Every other route answers 404. Nothing leaves the process.
/// </summary>
internal sealed class FakeMisskeyServer : IDisposable
{
    internal const string ListPath = "api/i/notifications";
    internal const string ChatPath = "api/chat/history";
    internal const string NotePath = "api/notes/show";
    internal const string MessagePath = "api/chat/messages/show";

    private readonly SortedDictionary<string, JsonObject> _notifications = new(StringComparer.Ordinal);
    private readonly List<JsonObject> _chat = [];

    internal FakeMisskeyServer()
    {
        Handler.On(ListPath, Answer);
        Handler.On(ChatPath, _ => FakeHttpAnswer.Json(new JsonArray(_chat.Select(node => (JsonNode)node.DeepClone()).ToArray()).ToJsonString()));
    }

    internal FakeMisskeyHttpHandler Handler { get; } = new();

    internal bool Ascending { get; set; } = true;

    internal IReadOnlyList<FakeHttpRequest> ListRequests => Handler.RequestsFor(ListPath);

    internal IReadOnlyList<FakeHttpRequest> ChatRequests => Handler.RequestsFor(ChatPath);

    internal void Add(JsonObject notification) => _notifications[notification["id"]!.GetValue<string>()] = notification;

    internal void AddChat(JsonObject message) => _chat.Add(message);

    internal FakeHttpAnswer Answer(FakeHttpRequest request)
    {
        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;
        var limit = root.GetProperty("limit").GetInt32();
        var since = root.TryGetProperty("sinceId", out var sinceValue) ? sinceValue.GetString() : null;
        var until = root.TryGetProperty("untilId", out var untilValue) ? untilValue.GetString() : null;
        var range = _notifications
            .Where(pair => (since is null || IsAfter(pair.Key, since)) && (until is null || IsAfter(until, pair.Key)))
            .Select(pair => pair.Value);
        var page = Ascending && since is not null && until is null
            ? range.Take(limit)
            : range.Reverse().Take(limit);
        return FakeHttpAnswer.Json(new JsonArray(page.Select(node => (JsonNode)node.DeepClone()).ToArray()).ToJsonString());
    }

    public void Dispose() => Handler.Dispose();

    private static bool IsAfter(string left, string right) =>
        left.Length != right.Length ? left.Length > right.Length : string.CompareOrdinal(left, right) > 0;
}
