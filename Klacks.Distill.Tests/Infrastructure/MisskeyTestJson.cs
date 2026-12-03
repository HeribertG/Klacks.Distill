// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Builds the JSON a Misskey server sends (shapes of F7, F15, F20, F22, F24, F25), for the fake server and the trust-boundary tests.
/// </summary>
internal static class MisskeyTestJson
{
    internal const string OwnUserId = "9z0aaaaaaa";
    internal const string SenderId = "9y0bbbbbbb";
    internal const string DefaultCreated = "2026-12-01T10:00:00.000Z";

    internal static JsonObject UserNode(
        string id = SenderId, string? username = "alice", string? name = "Alice", string? host = null, bool isBot = false)
    {
        var node = new JsonObject { ["id"] = id, ["isBot"] = isBot, ["avatarUrl"] = "https://elsewhere.example/avatar.png" };
        node["username"] = username;
        node["name"] = name;
        node["host"] = host;
        return node;
    }

    internal static JsonObject NoteNode(
        string id,
        string? text = "Hello owner",
        string? cw = null,
        string visibility = "public",
        string userId = SenderId,
        JsonObject? user = null,
        bool withFiles = false,
        string? replyId = null,
        string? created = DefaultCreated)
    {
        var node = new JsonObject
        {
            ["id"] = id,
            ["userId"] = userId,
            ["user"] = user ?? UserNode(userId),
            ["visibility"] = visibility,
            ["text"] = text,
            ["cw"] = cw,
            ["replyId"] = replyId,
            ["renoteId"] = null,
            ["fileIds"] = withFiles ? new JsonArray("9x0ccccccc") : new JsonArray(),
            ["files"] = withFiles ? new JsonArray(new JsonObject { ["id"] = "9x0ccccccc" }) : new JsonArray(),
        };
        if (created is not null)
        {
            node["createdAt"] = created;
        }

        return node;
    }

    internal static JsonObject NotificationNode(
        string id, string type = "mention", JsonNode? note = null, string? created = DefaultCreated)
    {
        var node = new JsonObject { ["id"] = id, ["type"] = type, ["userId"] = SenderId };
        if (note is not null)
        {
            node["note"] = note.DeepClone();
        }

        if (created is not null)
        {
            node["createdAt"] = created;
        }

        return node;
    }

    internal static string List(params JsonNode[] notifications) =>
        new JsonArray(notifications.Select(node => node.DeepClone()).ToArray()).ToJsonString();

    internal static JsonObject ChatMessageNode(
        string id,
        string fromUserId = SenderId,
        string? text = "Hello owner",
        string? toRoomId = null,
        bool withFile = false,
        JsonObject? fromUser = null,
        string? created = DefaultCreated)
    {
        var node = new JsonObject
        {
            ["id"] = id,
            ["fromUserId"] = fromUserId,
            ["fromUser"] = fromUser ?? UserNode(fromUserId),
            ["toUserId"] = toRoomId is null ? OwnUserId : null,
            ["toRoomId"] = toRoomId,
            ["text"] = text,
            ["fileId"] = withFile ? "9x0ccccccc" : null,
            ["isRead"] = false,
        };
        if (created is not null)
        {
            node["createdAt"] = created;
        }

        return node;
    }

    internal static string Chat(params JsonNode[] messages) => List(messages);

    internal static string Meta(string? version = "2025.4.0", string? uri = "https://misskey.example", string? name = "Misskey Example")
    {
        var node = new JsonObject();
        if (name is not null)
        {
            node["name"] = name;
        }

        if (version is not null)
        {
            node["version"] = version;
        }

        if (uri is not null)
        {
            node["uri"] = uri;
        }

        return node.ToJsonString();
    }

    internal static string CheckOk(
        string? token = "abcdefghij0123456789ABCDEFGHIJ01", string? userId = OwnUserId, string? username = "owner", string? host = null)
    {
        var user = new JsonObject { ["id"] = userId, ["username"] = username, ["host"] = host, ["name"] = "Owner" };
        var node = new JsonObject { ["ok"] = true, ["user"] = user };
        if (token is not null)
        {
            node["token"] = token;
        }

        return node.ToJsonString();
    }

    internal static string CheckPending() => new JsonObject { ["ok"] = false }.ToJsonString();
}
