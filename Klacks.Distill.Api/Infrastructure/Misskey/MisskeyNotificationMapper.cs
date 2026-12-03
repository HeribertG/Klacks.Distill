// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// The trust boundary for the notification list and for one shown note; it never throws. A notification is kept only when its type
/// is addressed to the owner (<see cref="MisskeyNotificationTypes.KindOf"/>: mention, reply and quote, a direct note as a direct
/// message) and it carries a note the owner did not write himself; every other type, a notification without a note and an own note
/// are noise (skipped, not counted). An addressed notification whose own id or note id is not a <see cref="MisskeyId"/>, whose time
/// cannot be read or whose sender has no usable name is malformed: dropped and counted. The sender is the author of the note, the
/// time is the one of the notification, the text is the note text with its content warning (<see cref="MisskeyMessageParts"/>). A
/// shown note has no notification around it: its own id is both ids, its own time is the time, and its kind follows its shape (a
/// direct note is a direct message, a note that replies is a reply, any other a mention).
/// </summary>
internal static class MisskeyNotificationMapper
{
    /// <summary>
    /// Maps the answer of the notification list; null when it is not an array.
    /// </summary>
    /// <param name="root">The answer of the notification list</param>
    /// <param name="ownUserId">The owner's user id on the server</param>
    internal static MisskeyNotificationPage? MapPage(JsonElement root, string ownUserId)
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

        return new MisskeyNotificationPage(items, seen, dropped, count);
    }

    /// <summary>
    /// Maps one element of the list.
    /// </summary>
    /// <param name="element">One element of the notification list</param>
    /// <param name="ownUserId">The owner's user id on the server</param>
    /// <param name="dropped">True when the item was malformed and is counted as dropped</param>
    /// <returns>The addressed notification, or null for noise and for a malformed item</returns>
    internal static AddressedNotification? Map(JsonElement element, string ownUserId, out bool dropped)
    {
        dropped = false;
        if (element.ValueKind != JsonValueKind.Object)
        {
            dropped = true;
            return null;
        }

        var note = MastodonJsonReader.Child(element, MisskeyApiConstants.NoteProperty);
        var kind = MisskeyNotificationTypes.KindOf(
            MastodonJsonReader.ReadString(element, MisskeyApiConstants.TypeProperty),
            MastodonJsonReader.ReadString(note, MisskeyApiConstants.VisibilityProperty));
        if (kind is null || note.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var id = MastodonJsonReader.ReadString(element, MisskeyApiConstants.IdProperty);
        var noteId = MastodonJsonReader.ReadString(note, MisskeyApiConstants.IdProperty);
        if (!MisskeyId.IsId(id) || !MisskeyId.IsId(noteId))
        {
            dropped = true;
            return null;
        }

        if (string.Equals(MastodonJsonReader.ReadString(note, MisskeyApiConstants.UserIdProperty), ownUserId, StringComparison.Ordinal))
        {
            return null;
        }

        return Build(id, noteId, kind.Value, MastodonJsonReader.ReadString(element, MisskeyApiConstants.CreatedAtProperty), note, out dropped);
    }

    /// <summary>
    /// Maps one note the server shows on its own.
    /// </summary>
    /// <param name="note">The packed note</param>
    /// <param name="ownUserId">The owner's user id on the server</param>
    /// <param name="dropped">True when the note was malformed and is counted as dropped</param>
    /// <returns>The note as an addressed notification, or null for an own note and for a malformed one</returns>
    internal static AddressedNotification? MapNote(JsonElement note, string ownUserId, out bool dropped)
    {
        dropped = false;
        var id = MastodonJsonReader.ReadString(note, MisskeyApiConstants.IdProperty);
        if (note.ValueKind != JsonValueKind.Object || !MisskeyId.IsId(id))
        {
            dropped = true;
            return null;
        }

        if (string.Equals(MastodonJsonReader.ReadString(note, MisskeyApiConstants.UserIdProperty), ownUserId, StringComparison.Ordinal))
        {
            return null;
        }

        var kind = MisskeyNotificationTypes.KindOf(
            MastodonJsonReader.ReadString(note, MisskeyApiConstants.ReplyIdProperty) is null
                ? MisskeyNotificationTypes.Mention
                : MisskeyNotificationTypes.Reply,
            MastodonJsonReader.ReadString(note, MisskeyApiConstants.VisibilityProperty));
        return Build(id, id, kind!.Value, MastodonJsonReader.ReadString(note, MisskeyApiConstants.CreatedAtProperty), note, out dropped);
    }

    private static AddressedNotification? Build(
        string id, string itemId, NetworkNotificationKind kind, string? createdRaw, JsonElement note, out bool dropped)
    {
        dropped = true;
        if (MisskeyMessageParts.SenderOf(MastodonJsonReader.Child(note, MisskeyApiConstants.UserProperty)) is not { } sender
            || !MisskeyMessageParts.TryReadUtc(createdRaw, out var createdUtc))
        {
            return null;
        }

        dropped = false;
        var text = MisskeyMessageParts.TextOf(
            MastodonJsonReader.ReadString(note, MisskeyApiConstants.WarningProperty),
            MastodonJsonReader.ReadString(note, MisskeyApiConstants.TextProperty));
        var hasFiles = MisskeyMessageParts.HasReference(note, MisskeyApiConstants.FileIdsProperty)
            || MisskeyMessageParts.HasReference(note, MisskeyApiConstants.FilesProperty);
        return new AddressedNotification(
            id, itemId, kind, sender.Name, sender.Address, text, createdUtc, sender.IsBot, MisskeyMessageParts.LabelOf(text, hasFiles));
    }
}
