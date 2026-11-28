// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using TL;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// Maps the TL objects of chat-list and message responses to Distill's own types, without message text: dates to UTC, peers to
/// <see cref="TelegramPeer"/> (with the in-memory access hash from the response's users and chats), users to names (first and last
/// name, else <c>@username</c>, else empty, never the numeric id; cleaned with <see cref="TextSanitizer.CleanName"/> and capped at
/// <see cref="TelegramDefaults.MaxNameChars"/>), with the bot flag and whether the user is the account's own, and basic groups and
/// supergroups to titles cleaned the same way (a channel without the <c>broadcast</c> flag is a supergroup, the library's own
/// <c>IsGroup</c> rule, pinned by a test). Channels, forbidden chats and folder entries are left out of the chats. Only Telegram's
/// bare positive ids are used; an entry with a zero or negative id (the marked <c>-100…</c> form) is dropped, so one odd entry never
/// fails a page and never becomes a peer key. Reads fields only, never a library property.
/// </summary>
internal static class TelegramTlMapper
{
    private const string UsernamePrefix = "@";
    private const char NameSeparator = ' ';

    internal static DateTime Utc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };

    internal static long? UserOf(Peer? peer) => peer is PeerUser { user_id: > 0 } user ? user.user_id : null;

    internal static IReadOnlyDictionary<long, TelegramUserInfo> Users(IReadOnlyDictionary<long, User>? users, long selfUserId)
    {
        var result = new Dictionary<long, TelegramUserInfo>();
        foreach (var user in (users ?? new Dictionary<long, User>()).Values)
        {
            if (user is null || user.id <= 0)
            {
                continue;
            }

            result[user.id] = new TelegramUserInfo(
                user.id,
                NameOf(user),
                user.flags.HasFlag(User.Flags.bot),
                user.id == selfUserId || user.flags.HasFlag(User.Flags.self));
        }

        return result;
    }

    internal static IReadOnlyDictionary<string, TelegramChatInfo> Chats(IReadOnlyDictionary<long, ChatBase>? chats)
    {
        var result = new Dictionary<string, TelegramChatInfo>(StringComparer.Ordinal);
        foreach (var chat in (chats ?? new Dictionary<long, ChatBase>()).Values)
        {
            switch (chat)
            {
                case Chat { id: > 0 } group:
                    var groupKey = TelegramMessageId.PeerKey(TelegramPeerKind.BasicGroup, group.id);
                    result[groupKey] = new TelegramChatInfo(groupKey, Title(group.title), false);
                    break;
                case Channel { id: > 0 } supergroup when IsSupergroup(supergroup):
                    var supergroupKey = TelegramMessageId.PeerKey(TelegramPeerKind.Supergroup, supergroup.id);
                    result[supergroupKey] = new TelegramChatInfo(supergroupKey, Title(supergroup.title), false);
                    break;
            }
        }

        return result;
    }

    internal static TelegramPeer? PeerOf(Peer? peer, IReadOnlyDictionary<long, User>? users, IReadOnlyDictionary<long, ChatBase>? chats) =>
        peer switch
        {
            PeerUser { user_id: > 0 } user when users?.TryGetValue(user.user_id, out var found) == true && found is not null =>
                new TelegramPeer(TelegramPeerKind.User, user.user_id, found.access_hash),
            PeerChat { chat_id: > 0 } chat => new TelegramPeer(TelegramPeerKind.BasicGroup, chat.chat_id, 0),
            PeerChannel { channel_id: > 0 } channel when chats?.TryGetValue(channel.channel_id, out var found) == true && found is Channel known =>
                new TelegramPeer(
                    IsSupergroup(known) ? TelegramPeerKind.Supergroup : TelegramPeerKind.Channel, channel.channel_id, known.access_hash),
            _ => null,
        };

    internal static InputPeer InputOf(TelegramPeer peer) => peer.Kind switch
    {
        TelegramPeerKind.User => new InputPeerUser(peer.Id, peer.AccessHash),
        TelegramPeerKind.BasicGroup => new InputPeerChat(peer.Id),
        _ => new InputPeerChannel(peer.Id, peer.AccessHash),
    };

    private static bool IsSupergroup(Channel channel) => !channel.flags.HasFlag(Channel.Flags.broadcast);

    private static string NameOf(User user)
    {
        var parts = new[] { user.first_name, user.last_name }
            .Select(part => TextSanitizer.CleanName(part, TelegramDefaults.MaxNameChars))
            .Where(part => part.Length > 0);
        var name = TextSanitizer.CleanName(string.Join(NameSeparator, parts), TelegramDefaults.MaxNameChars);
        if (name.Length > 0)
        {
            return name;
        }

        var username = TextSanitizer.CleanName(user.username, TelegramDefaults.MaxNameChars);
        return username.Length == 0 ? string.Empty : TextSanitizer.CleanName(UsernamePrefix + username, TelegramDefaults.MaxNameChars);
    }

    private static string Title(string? title) => TextSanitizer.CleanName(title, TelegramDefaults.MaxNameChars);
}
