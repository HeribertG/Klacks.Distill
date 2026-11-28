// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using TL;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// The one place that reads the text of a Telegram message (guard test). It returns <see cref="TelegramMessageInfo"/>: id, date (UTC),
/// sender (the <c>from_id</c> user; without one, the account itself for his own message, else the partner of a private chat; nobody
/// for a message sent as a channel or a channel post), whether it is his own (<c>out</c>) or a service message, whether a
/// <c>messageEntityMentionName</c> entity names him (decided from the entity type and its user id, never from the text and never
/// from the server's <c>mentioned</c> flag, which a reply sets too), whether it replies to a message (a <c>messageReplyHeader</c>;
/// inside a forum topic every message carries one that points at the topic, so there only a header that also names the topic's top
/// message, <c>reply_to_top_id</c>, is a reply to another message),
/// and of the text only the shared preview (<see cref="NotifyPreview.Build"/>, Amendment A) when <paramref name="withPreview"/> is
/// set. A message whose preview would be empty gets the label key of its media in every mode (photo, voice, video, sticker, file,
/// poll, location, other; the vocabulary of <see cref="NotifyPreviewLabels"/> shared with Slack). Everything else (forward origin,
/// author signature, quote, link targets, poll, contact and venue texts, file names, service actions) is dropped. An empty message
/// slot or a message without a positive id gives null.
/// </summary>
internal static class TelegramMessageMapper
{
    /// <param name="message">One message of a response</param>
    /// <param name="selfUserId">The account's own Telegram user id</param>
    /// <param name="withPreview">Whether the preview may leave the mapper</param>
    internal static TelegramMessageInfo? ToInfo(MessageBase? message, long selfUserId, bool withPreview) => message switch
    {
        Message { id: > 0 } text => FromMessage(text, selfUserId, withPreview),
        MessageService { id: > 0 } service => FromService(service, selfUserId),
        _ => null,
    };

    private static TelegramMessageInfo FromMessage(Message text, long selfUserId, bool withPreview)
    {
        var outgoing = text.flags.HasFlag(Message.Flags.out_);
        var preview = NotifyPreview.Build(text.message);
        var mentionsSelf = text.entities?.OfType<MessageEntityMentionName>().Any(entity => entity.user_id == selfUserId) == true;
        return new TelegramMessageInfo(
            text.id,
            TelegramTlMapper.Utc(text.date),
            SenderOf(text.from_id, text.peer_id, outgoing, selfUserId),
            outgoing,
            false,
            mentionsSelf,
            RepliesToAMessage(text.reply_to),
            withPreview ? preview : string.Empty,
            preview.Length == 0 ? LabelOf(text.media) : null);
    }

    private static TelegramMessageInfo FromService(MessageService service, long selfUserId)
    {
        var outgoing = service.flags.HasFlag(MessageService.Flags.out_);
        return new TelegramMessageInfo(
            service.id,
            TelegramTlMapper.Utc(service.date),
            SenderOf(service.from_id, service.peer_id, outgoing, selfUserId),
            outgoing,
            true,
            false,
            false,
            string.Empty,
            null);
    }

    private static bool RepliesToAMessage(MessageReplyHeaderBase? header) =>
        header is MessageReplyHeader reply
        && (!reply.flags.HasFlag(MessageReplyHeader.Flags.forum_topic) || reply.flags.HasFlag(MessageReplyHeader.Flags.has_reply_to_top_id));

    private static long? SenderOf(Peer? from, Peer? peer, bool outgoing, long selfUserId)
    {
        if (from is not null)
        {
            return TelegramTlMapper.UserOf(from);
        }

        if (outgoing)
        {
            return selfUserId > 0 ? selfUserId : null;
        }

        return TelegramTlMapper.UserOf(peer);
    }

    private static string? LabelOf(MessageMedia? media) => media switch
    {
        null => null,
        MessageMediaPhoto => NotifyPreviewLabels.Photo,
        MessageMediaGeo or MessageMediaGeoLive or MessageMediaVenue => NotifyPreviewLabels.Location,
        MessageMediaPoll => NotifyPreviewLabels.Poll,
        MessageMediaDocument document => DocumentLabelOf(document),
        _ => NotifyPreviewLabels.Other,
    };

    private static string DocumentLabelOf(MessageMediaDocument document)
    {
        var attributes = (document.document as Document)?.attributes ?? [];
        if (document.flags.HasFlag(MessageMediaDocument.Flags.voice)
            || attributes.OfType<DocumentAttributeAudio>().Any(audio => audio.flags.HasFlag(DocumentAttributeAudio.Flags.voice)))
        {
            return NotifyPreviewLabels.Voice;
        }

        if (attributes.OfType<DocumentAttributeSticker>().Any())
        {
            return NotifyPreviewLabels.Sticker;
        }

        if (document.flags.HasFlag(MessageMediaDocument.Flags.video)
            || document.flags.HasFlag(MessageMediaDocument.Flags.round)
            || attributes.OfType<DocumentAttributeVideo>().Any())
        {
            return NotifyPreviewLabels.Video;
        }

        return NotifyPreviewLabels.File;
    }
}
