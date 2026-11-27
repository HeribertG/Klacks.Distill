// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// The complete allow-list of Slack methods Distill may call (design section 3.2), all of them read-only, and the user scopes each
/// needs (design section 3.1). <see cref="SlackApiClient"/> refuses any other method before anything is sent; the guard tests keep
/// every other Slack method name out of the source.
/// </summary>
public static class SlackApiMethods
{
    public const string AuthTest = "auth.test";
    public const string UsersConversations = "users.conversations";
    public const string ConversationsHistory = "conversations.history";
    public const string ConversationsReplies = "conversations.replies";
    public const string SearchMessages = "search.messages";
    public const string UsersInfo = "users.info";

    public const string ImReadScope = "im:read";
    public const string MpimReadScope = "mpim:read";
    public const string ImHistoryScope = "im:history";
    public const string MpimHistoryScope = "mpim:history";
    public const string ChannelsHistoryScope = "channels:history";
    public const string GroupsHistoryScope = "groups:history";
    public const string SearchReadScope = "search:read";
    public const string UsersReadScope = "users:read";

    public static readonly FrozenSet<string> ReadMethods = new[]
    {
        AuthTest, UsersConversations, ConversationsHistory, ConversationsReplies, SearchMessages, UsersInfo,
    }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly FrozenDictionary<string, IReadOnlyList<string>> ScopesByMethod = new Dictionary<string, IReadOnlyList<string>>
    {
        [AuthTest] = [],
        [UsersConversations] = [ImReadScope, MpimReadScope],
        [ConversationsHistory] = [ImHistoryScope, MpimHistoryScope],
        [ConversationsReplies] = [ImHistoryScope, MpimHistoryScope, ChannelsHistoryScope, GroupsHistoryScope],
        [SearchMessages] = [SearchReadScope],
        [UsersInfo] = [UsersReadScope],
    }.ToFrozenDictionary(StringComparer.Ordinal);
}
