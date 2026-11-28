// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// One chat of the fake Telegram: its peer, its title (groups) and its messages; pinned, archived or gone as a test sets it.
/// </summary>
internal sealed class FakeTelegramChat(TelegramPeer peer, string title = "")
{
    internal TelegramPeer Peer { get; } = peer;

    internal string Title { get; } = title;

    internal List<FakeTelegramMessage> Messages { get; } = [];

    internal bool IsPinned { get; set; }

    internal int FolderId { get; set; }

    internal bool Gone { get; set; }

    internal int TopId => Messages.Count == 0 ? 0 : Messages.Max(message => message.Id);

    internal DateTime TopUtc =>
        Messages.Count == 0 ? DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc) : Messages.MaxBy(message => message.Id)!.DateUtc;
}
