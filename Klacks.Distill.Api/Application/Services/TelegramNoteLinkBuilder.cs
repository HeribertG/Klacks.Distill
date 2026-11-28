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
/// documented message link, and a private chat has only <c>t.me/&lt;username&gt;</c>, which opens the chat rather than the message and
/// would need a stored username (decision D22): both get null. The id is parsed by <see cref="TelegramMessageId"/>, so only digits reach
/// the fixed format.
/// </summary>
public sealed class TelegramNoteLinkBuilder : INoteLinkBuilder
{
    private const string SupergroupMessageLinkFormat = "https://t.me/c/{0}/{1}";

    public SourceKind Kind => SourceKind.Telegram;

    public NoteOpenLink? Link(NoteLinkSource source) =>
        Build(source) is { } url ? NoteOpenLink.Direct(NoteOpenLinkKind.Exact, url) : null;

    public string? Build(NoteLinkSource source) =>
        TelegramMessageId.TryParse(source.ExternalId, out var kind, out var peerId, out var messageId) && kind == TelegramPeerKind.Supergroup
            ? string.Format(CultureInfo.InvariantCulture, SupergroupMessageLinkFormat, peerId, messageId)
            : null;
}
