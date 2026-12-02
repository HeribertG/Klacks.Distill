// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Builds the JSON a Discourse forum sends (shapes of F18, F20, F23, F25), for the fake forum and the trust-boundary tests.
/// </summary>
internal static class DiscourseTestJson
{
    internal const string DefaultCreated = "2026-12-01T10:00:00.000Z";
    internal const string LoadMoreUrl = "/notifications?offset=60&username=owner&recent=true";

    internal static JsonObject NotificationNode(
        long id,
        int type = 1,
        long? postId = 5001,
        string? originalUserName = "alice",
        string? topicTitle = "A topic",
        string? created = DefaultCreated,
        string displayUserName = "alice")
    {
        var data = new JsonObject { ["display_username"] = displayUserName, ["revision_number"] = null };
        if (topicTitle is not null)
        {
            data["topic_title"] = topicTitle;
        }

        if (postId is not null)
        {
            data["original_post_id"] = postId;
        }

        if (originalUserName is not null)
        {
            data["original_username"] = originalUserName;
        }

        var node = new JsonObject
        {
            ["id"] = id,
            ["user_id"] = 7,
            ["notification_type"] = type,
            ["read"] = false,
            ["high_priority"] = false,
            ["post_number"] = 3,
            ["topic_id"] = 900,
            ["fancy_title"] = topicTitle,
            ["slug"] = "a-topic",
            ["data"] = data,
        };
        if (created is not null)
        {
            node["created_at"] = created;
        }

        return node;
    }

    internal static string List(params JsonNode[] notifications) =>
        new JsonObject
        {
            ["notifications"] = new JsonArray(notifications.Select(node => node.DeepClone()).ToArray()),
            ["total_rows_notifications"] = notifications.Length,
            ["seen_notification_id"] = 1,
            ["load_more_notifications"] = LoadMoreUrl,
        }.ToJsonString();

    internal static string Post(long id, string? userName = "alice", string? raw = "Hello **owner**", string? deletedAt = null)
    {
        var node = new JsonObject
        {
            ["id"] = id,
            ["name"] = "Alice",
            ["cooked"] = "<p>Hello <strong>owner</strong></p>",
            ["created_at"] = DefaultCreated,
            ["post_number"] = 3,
            ["topic_id"] = 900,
            ["post_type"] = 1,
            ["deleted_at"] = deletedAt,
            ["hidden"] = raw is null,
        };
        if (userName is not null)
        {
            node["username"] = userName;
        }

        if (raw is not null)
        {
            node["raw"] = raw;
        }

        return node.ToJsonString();
    }

    internal static string Me(JsonNode? id, string? userName) =>
        new JsonObject
        {
            ["current_user"] = new JsonObject { ["id"] = id, ["username"] = userName, ["name"] = "Owner", ["unread_notifications"] = 0 },
        }.ToJsonString();

    internal static string Forbidden(string errorType) =>
        new JsonObject { ["errors"] = new JsonArray("You are not permitted to view the requested resource."), ["error_type"] = errorType }
            .ToJsonString();
}
