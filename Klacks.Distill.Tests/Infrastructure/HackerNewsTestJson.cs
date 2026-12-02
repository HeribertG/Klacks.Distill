// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Builds the JSON of the Hacker News API (a user, a story, a comment) for the fake API, in the shapes of the live answers the plan
/// recorded (L1-L4).
/// </summary>
internal static class HackerNewsTestJson
{
    internal static string User(string id, params long[] submitted) =>
        new JsonObject
        {
            ["id"] = id,
            ["created"] = 1263256091,
            ["delay"] = 0,
            ["karma"] = 1,
            ["submitted"] = new JsonArray(submitted.Select(value => (JsonNode)JsonValue.Create(value)!).ToArray()),
        }.ToJsonString();

    internal static string Story(long id, string by, DateTime createdUtc, string title, params long[] kids) =>
        Item(id, "story", by, createdUtc, kids, title: title);

    internal static string Comment(
        long id, string? by, long parent, DateTime createdUtc, string? text, long[]? kids = null, bool deleted = false, bool dead = false) =>
        Item(id, "comment", by, createdUtc, kids ?? [], parent: parent, text: text, deleted: deleted, dead: dead);

    internal static string Item(
        long id, string type, string? by, DateTime? createdUtc, long[] kids, long? parent = null, string? title = null, string? text = null,
        bool deleted = false, bool dead = false)
    {
        var item = new JsonObject { ["id"] = id, ["type"] = type };
        if (by is not null)
        {
            item["by"] = by;
        }

        if (createdUtc is { } created)
        {
            item["time"] = new DateTimeOffset(created).ToUnixTimeSeconds();
        }

        if (parent is { } parentId)
        {
            item["parent"] = parentId;
        }

        if (title is not null)
        {
            item["title"] = title;
        }

        if (text is not null)
        {
            item["text"] = text;
        }

        if (deleted)
        {
            item["deleted"] = true;
        }

        if (dead)
        {
            item["dead"] = true;
        }

        if (kids.Length > 0)
        {
            item["kids"] = new JsonArray(kids.Select(value => (JsonNode)JsonValue.Create(value)!).ToArray());
        }

        return item.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }
}
