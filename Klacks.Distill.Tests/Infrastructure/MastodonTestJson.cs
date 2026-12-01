// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Builds the JSON a Mastodon instance sends, for the fake instance and the trust-boundary tests. Only the members Distill reads.
/// </summary>
internal static class MastodonTestJson
{
    internal const string DefaultCreated = "2026-12-01T10:00:00.000Z";

    internal static string Notification(
        string id,
        string type = "mention",
        string? statusId = "5001",
        string accountId = "2002",
        string acct = "bob@remote.example",
        string displayName = "Bob",
        string content = "<p>Hello</p>",
        string visibility = "public",
        string? inReplyToAccountId = null,
        string spoilerText = "",
        bool bot = false,
        string created = DefaultCreated) =>
        NotificationNode(id, type, statusId, accountId, acct, displayName, content, visibility, inReplyToAccountId, spoilerText, bot, created)
            .ToJsonString();

    internal static JsonObject NotificationNode(
        string id,
        string type = "mention",
        string? statusId = "5001",
        string accountId = "2002",
        string acct = "bob@remote.example",
        string displayName = "Bob",
        string content = "<p>Hello</p>",
        string visibility = "public",
        string? inReplyToAccountId = null,
        string spoilerText = "",
        bool bot = false,
        string created = DefaultCreated)
    {
        var node = new JsonObject
        {
            ["id"] = id,
            ["type"] = type,
            ["created_at"] = created,
            ["account"] = new JsonObject { ["id"] = accountId, ["acct"] = acct, ["display_name"] = displayName, ["bot"] = bot },
        };
        if (statusId is not null)
        {
            node["status"] = new JsonObject
            {
                ["id"] = statusId,
                ["visibility"] = visibility,
                ["content"] = content,
                ["spoiler_text"] = spoilerText,
                ["in_reply_to_account_id"] = inReplyToAccountId,
            };
        }

        return node;
    }

    internal static string List(params string[] notifications) => "[" + string.Join(",", notifications) + "]";

    internal static string Account(string id = "1001", string acct = "owner", string displayName = "Owner") =>
        new JsonObject { ["id"] = id, ["acct"] = acct, ["display_name"] = displayName }.ToJsonString();

    internal static string App(params string[] scopes) =>
        new JsonObject { ["name"] = "distill", ["scopes"] = new JsonArray(scopes.Select(scope => (JsonNode)JsonValue.Create(scope)!).ToArray()) }
            .ToJsonString();

    internal static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement;
}
