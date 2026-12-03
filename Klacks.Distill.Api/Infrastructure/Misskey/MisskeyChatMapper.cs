// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// The trust boundary for the chat history and for one shown chat message; it never throws. A message is kept only when it is a 1:1
/// message from someone else: an own message and a message to a room are noise (skipped, not counted). A message whose id or sender
/// id is not a <see cref="MisskeyId"/>, whose time cannot be read or whose sender has no usable name is malformed: dropped and
/// counted. Every kept message is a direct message with its own id as both ids; the text is cleaned and cut like a note
/// (<see cref="MisskeyMessageParts"/>), a file without text gets the file label.
/// </summary>
internal static class MisskeyChatMapper
{
    /// <summary>
    /// Maps the answer of the chat history; null when it is not an array.
    /// </summary>
    /// <param name="root">The answer of the chat history</param>
    /// <param name="ownUserId">The owner's user id on the server</param>
    internal static MisskeyChatPage? MapPage(JsonElement root, string ownUserId)
    {
        if (root.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var items = new List<AddressedNotification>();
        var seen = new List<string>();
        var dropped = 0;
        var count = 0;
        foreach (var element in root.EnumerateArray())
        {
            count++;
            if (MastodonJsonReader.ReadString(element, MisskeyApiConstants.IdProperty) is { } id && MisskeyId.IsId(id))
            {
                seen.Add(id);
            }

            if (Map(element, ownUserId, out var wasDropped) is { } item)
            {
                items.Add(item);
            }

            if (wasDropped)
            {
                dropped++;
            }
        }

        return new MisskeyChatPage(items, seen, dropped, count);
    }

    /// <summary>
    /// Maps one chat message.
    /// </summary>
    /// <param name="element">One message of the history, or one shown message</param>
    /// <param name="ownUserId">The owner's user id on the server</param>
    /// <param name="dropped">True when the message was malformed and is counted as dropped</param>
    /// <returns>The direct message, or null for noise and for a malformed message</returns>
    internal static AddressedNotification? Map(JsonElement element, string ownUserId, out bool dropped)
    {
        dropped = false;
        var id = MastodonJsonReader.ReadString(element, MisskeyApiConstants.IdProperty);
        var fromUserId = MastodonJsonReader.ReadString(element, MisskeyApiConstants.FromUserIdProperty);
        if (element.ValueKind != JsonValueKind.Object || !MisskeyId.IsId(id) || !MisskeyId.IsId(fromUserId))
        {
            dropped = true;
            return null;
        }

        if (string.Equals(fromUserId, ownUserId, StringComparison.Ordinal)
            || MastodonJsonReader.Child(element, MisskeyApiConstants.ToRoomIdProperty).ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null))
        {
            return null;
        }

        if (MisskeyMessageParts.SenderOf(MastodonJsonReader.Child(element, MisskeyApiConstants.FromUserProperty)) is not { } sender
            || !MisskeyMessageParts.TryReadUtc(MastodonJsonReader.ReadString(element, MisskeyApiConstants.CreatedAtProperty), out var createdUtc))
        {
            dropped = true;
            return null;
        }

        var text = MisskeyMessageParts.TextOf(null, MastodonJsonReader.ReadString(element, MisskeyApiConstants.TextProperty));
        var hasFile = MisskeyMessageParts.HasReference(element, MisskeyApiConstants.FileIdProperty)
            || MisskeyMessageParts.HasReference(element, MisskeyApiConstants.FileProperty);
        return new AddressedNotification(
            id, id, NetworkNotificationKind.DirectMessage, sender.Name, sender.Address, text, createdUtc, sender.IsBot,
            MisskeyMessageParts.LabelOf(text, hasFile));
    }
}
