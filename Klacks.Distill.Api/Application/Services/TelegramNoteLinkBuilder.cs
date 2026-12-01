// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The "open in Telegram" link of a Telegram note, built at read time from the stored external id alone. Only a supergroup message has
/// one: <c>https://t.me/c/&lt;channel id&gt;/&lt;message id&gt;</c> (Telegram's message link for "public or private groups and channels",
/// where the channel part is the channel or supergroup id; core.telegram.org/api/links, read 2026-11-27). A basic group has no
/// documented message link and gets null. A private chat gets <c>tg://user?id=&lt;user id&gt;</c> with the kind
/// <see cref="NoteOpenLinkKind.App"/>: it only brings Telegram forward (it opens neither the message nor reliably the chat; owner test
/// 2026-12-01), so the UI labels it "Open Telegram". The id is parsed by <see cref="TelegramMessageId"/>, so only digits reach the
/// fixed formats.
/// </summary>
public sealed class TelegramNoteLinkBuilder : INoteLinkBuilder
{
    private const string SupergroupMessageLinkFormat = "https://t.me/c/{0}/{1}";
    private const string UserAppLinkFormat = "tg://user?id={0}";

    public SourceKind Kind => SourceKind.Telegram;

    public NoteOpenLink? Link(NoteLinkSource source)
    {
        if (!TelegramMessageId.TryParse(source.ExternalId, out var kind, out var peerId, out var messageId))
        {
            return null;
        }

        return kind switch
        {
            TelegramPeerKind.Supergroup => NoteOpenLink.Direct(
                NoteOpenLinkKind.Exact, string.Format(CultureInfo.InvariantCulture, SupergroupMessageLinkFormat, peerId, messageId)),
            TelegramPeerKind.User => NoteOpenLink.Direct(
                NoteOpenLinkKind.App, string.Format(CultureInfo.InvariantCulture, UserAppLinkFormat, peerId)),
            _ => null,
        };
    }

    public string? Build(NoteLinkSource source) => Link(source)?.Url;
}
