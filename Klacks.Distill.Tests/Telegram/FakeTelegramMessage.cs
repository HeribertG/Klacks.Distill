// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// One message of the fake Telegram: id, date, sender, text (the fake applies the preview rule like the mapper), and the flags the
/// mapper would read from metadata. <see cref="FoundByMentionSearch"/> says whether Telegram's mention filter returns it.
/// </summary>
internal sealed record FakeTelegramMessage(
    int Id,
    DateTime DateUtc,
    long SenderUserId,
    string Text = "",
    bool Outgoing = false,
    bool IsService = false,
    bool MentionsSelf = false,
    bool IsReply = false,
    string? ContentLabel = null,
    bool FoundByMentionSearch = false);
