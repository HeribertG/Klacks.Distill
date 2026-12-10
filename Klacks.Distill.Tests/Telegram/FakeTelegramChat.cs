// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// One chat of the fake Telegram: its peer, its title (groups) and its messages; pinned, archived or gone as a test sets it, and a top
/// message the chat list names although the history no longer has it (<see cref="TopOverride"/>, a message deleted meanwhile), and a
/// top message whose date the chat list does not carry (<see cref="TopDateMissing"/>: the chat keeps its place in the list, but its
/// dialog shows no date, as the real wrapper reports a top message missing from the answer, and no next page starts after it). Its
/// dialog carries <see cref="ReadInboxMaxId"/> (Telegram's <c>read_inbox_max_id</c>) and whether its top message is the owner's own.
/// </summary>
internal sealed class FakeTelegramChat(TelegramPeer peer, string title = "")
{
    internal TelegramPeer Peer { get; } = peer;

    internal string Title { get; } = title;

    internal List<FakeTelegramMessage> Messages { get; } = [];

    internal bool IsPinned { get; set; }

    internal int FolderId { get; set; }

    internal bool Gone { get; set; }

    internal (int Id, DateTime Utc)? TopOverride { get; set; }

    internal bool TopDateMissing { get; set; }

    internal int ReadInboxMaxId { get; set; }

    internal bool TopOutgoing => TopOverride is null && Messages.Count > 0 && Messages.MaxBy(message => message.Id)!.Outgoing;

    internal DateTime ReportedTopUtc => TopDateMissing ? DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc) : TopUtc;

    internal int TopId => TopOverride?.Id ?? (Messages.Count == 0 ? 0 : Messages.Max(message => message.Id));

    internal DateTime TopUtc => TopOverride?.Utc
        ?? (Messages.Count == 0 ? DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc) : Messages.MaxBy(message => message.Id)!.DateUtc);
}
