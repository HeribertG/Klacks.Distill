// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Klacks.Distill.Tests.Infrastructure;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A Mastodon instance in memory on top of <see cref="FakeMastodonHttpHandler"/>: it answers the notification list from the notifications added
/// to it (newest first for no cursor and for <c>max_id</c>, the notifications immediately newer than <c>min_id</c> for <c>min_id</c>,
/// always listed newest first, <c>limit</c> honoured, <c>types[]</c> honoured unless <see cref="HonoursTypes"/> is switched off, the
/// way a server that only imitates the API behaves) and one notification by its id. Ids are numeric strings compared by length then
/// ordinal. Nothing leaves the process; <see cref="Violations"/> lists every request that was not a GET to one of the four paths.
/// </summary>
internal sealed class FakeMastodonServer : IDisposable
{
    internal const string ListPath = "api/v1/notifications";
    internal const string OnePathPrefix = "api/v1/notifications/";
    internal const string AppPath = "api/v1/apps/verify_credentials";
    internal const string MePath = "api/v1/accounts/verify_credentials";
    internal const int DefaultLimit = 40;
    internal const string RemainingHeader = "X-RateLimit-Remaining";

    private static readonly string[] AllowedPaths = [ListPath, AppPath, MePath];

    private readonly List<JsonObject> _notifications = [];

    internal FakeMastodonServer()
    {
        Handler = new FakeMastodonHttpHandler();
        Handler.On(ListPath, Answer);
    }

    internal FakeMastodonHttpHandler Handler { get; }

    internal bool HonoursTypes { get; set; } = true;

    internal Action<FakeMastodonRequest>? DuringList { get; set; }

    internal IReadOnlyList<FakeMastodonRequest> ListRequests => Handler.RequestsFor(ListPath);

    internal IReadOnlyList<FakeMastodonRequest> Violations =>
        Handler.Requests
            .Where(request => request.HttpMethod != HttpMethod.Get
                || !(AllowedPaths.Contains(request.Path, StringComparer.Ordinal)
                    || (request.Path.StartsWith(OnePathPrefix, StringComparison.Ordinal) && request.Path.Length > OnePathPrefix.Length)))
            .ToList();

    internal void Add(JsonObject notification)
    {
        _notifications.Add(notification);
        var id = (string)notification["id"]!;
        Handler.On(OnePathPrefix + id, _ => FakeMastodonAnswer.Json(notification.ToJsonString()));
    }

    internal void Add(params JsonObject[] notifications)
    {
        foreach (var notification in notifications)
        {
            Add(notification);
        }
    }

    public void Dispose() => Handler.Dispose();

    private static int Compare(string left, string right) =>
        left.Length != right.Length ? left.Length.CompareTo(right.Length) : string.CompareOrdinal(left, right);

    internal FakeMastodonAnswer Answer(FakeMastodonRequest request)
    {
        DuringList?.Invoke(request);
        var limit = request.Query.TryGetValue("limit", out var raw) && int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : DefaultLimit;
        IEnumerable<JsonObject> candidates = _notifications;
        if (HonoursTypes && request.Query.TryGetValue("types[]", out var type))
        {
            candidates = candidates.Where(notification => (string?)notification["type"] == type);
        }

        var ordered = candidates.OrderBy(notification => (string)notification["id"]!, Comparer<string>.Create(Compare)).ToList();
        IEnumerable<JsonObject> page;
        if (request.Query.TryGetValue("min_id", out var minId))
        {
            page = ordered.Where(notification => Compare((string)notification["id"]!, minId) > 0).Take(limit);
        }
        else if (request.Query.TryGetValue("max_id", out var maxId))
        {
            page = ordered.Where(notification => Compare((string)notification["id"]!, maxId) < 0).TakeLast(limit);
        }
        else
        {
            page = ordered.TakeLast(limit);
        }

        var body = "[" + string.Join(",", page.Reverse().Select(notification => notification.ToJsonString())) + "]";
        return new FakeMastodonAnswer(HttpStatusCode.OK, body);
    }
}
