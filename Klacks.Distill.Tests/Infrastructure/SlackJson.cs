// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Builds Slack answers the way the Web API sends them (snake_case, <c>ok</c> flag, <c>response_metadata.next_cursor</c>). Values a
/// test leaves out are written as JSON null, which the client treats like a missing property.
/// </summary>
internal static class SlackJson
{
    internal static string Error(string code) => Serialize(new Dictionary<string, object?> { ["ok"] = false, ["error"] = code });

    internal static string AuthTest(string teamId, string team, string userId, string user, string url) =>
        Serialize(new Dictionary<string, object?>
        {
            ["ok"] = true, ["url"] = url, ["team"] = team, ["user"] = user, ["team_id"] = teamId, ["user_id"] = userId,
        });

    internal static object Im(string id, string partnerUserId) =>
        new Dictionary<string, object?> { ["id"] = id, ["is_im"] = true, ["user"] = partnerUserId };

    internal static object Mpim(string id) => new Dictionary<string, object?> { ["id"] = id, ["is_mpim"] = true };

    internal static string Conversations(string? nextCursor, params object[] channels) =>
        Serialize(new Dictionary<string, object?>
        {
            ["ok"] = true, ["channels"] = channels, ["response_metadata"] = new Dictionary<string, object?> { ["next_cursor"] = nextCursor ?? string.Empty },
        });

    internal static object Message(
        string ts, string? user, string text, string? threadTs = null, int? replyCount = null, string? subtype = null, string? botId = null,
        string? fileMimeType = null, string? botProfileName = null, string? username = null) =>
        new Dictionary<string, object?>
        {
            ["type"] = "message", ["ts"] = ts, ["user"] = user, ["text"] = text, ["thread_ts"] = threadTs, ["reply_count"] = replyCount,
            ["subtype"] = subtype, ["bot_id"] = botId, ["username"] = username,
            ["bot_profile"] = botProfileName is null ? null : new Dictionary<string, object?> { ["id"] = botId, ["name"] = botProfileName, ["app_id"] = "A0APP001" },
            ["files"] = fileMimeType is null ? null : new object[] { new Dictionary<string, object?> { ["mimetype"] = fileMimeType } },
        };

    internal static string History(string? nextCursor, params object[] messagesNewestFirst) =>
        Serialize(new Dictionary<string, object?>
        {
            ["ok"] = true, ["messages"] = messagesNewestFirst, ["has_more"] = nextCursor is not null,
            ["response_metadata"] = new Dictionary<string, object?> { ["next_cursor"] = nextCursor ?? string.Empty },
        });

    internal static string Replies(params object[] messagesOldestFirst) =>
        Serialize(new Dictionary<string, object?> { ["ok"] = true, ["messages"] = messagesOldestFirst, ["has_more"] = false });

    internal static object Match(string channelId, string channelName, string ts, string? user, string text, string? username = null) =>
        new Dictionary<string, object?>
        {
            ["channel"] = new Dictionary<string, object?> { ["id"] = channelId, ["name"] = channelName }, ["ts"] = ts, ["user"] = user,
            ["text"] = text, ["username"] = username,
        };

    internal static string Search(int page, int pages, params object[] matchesNewestFirst) =>
        Serialize(new Dictionary<string, object?>
        {
            ["ok"] = true,
            ["messages"] = new Dictionary<string, object?>
            {
                ["matches"] = matchesNewestFirst, ["paging"] = new Dictionary<string, object?> { ["page"] = page, ["pages"] = pages },
            },
        });

    internal static string ConversationInfo(string id, string? lastRead) =>
        Serialize(new Dictionary<string, object?>
        {
            ["ok"] = true,
            ["channel"] = new Dictionary<string, object?> { ["id"] = id, ["is_im"] = true, ["last_read"] = lastRead, ["unread_count"] = 3 },
        });

    internal static string User(string? displayName, string? realName, string name, bool isBot = false) =>
        Serialize(new Dictionary<string, object?>
        {
            ["ok"] = true,
            ["user"] = new Dictionary<string, object?>
            {
                ["name"] = name, ["real_name"] = realName, ["is_bot"] = isBot,
                ["profile"] = new Dictionary<string, object?> { ["display_name"] = displayName, ["real_name"] = realName },
            },
        });

    private static string Serialize(object value) => JsonSerializer.Serialize(value);
}
