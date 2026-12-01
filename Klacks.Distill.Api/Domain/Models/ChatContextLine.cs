// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One earlier message of the same conversation, for the prompt only; lives in memory, never stored. <see cref="ExternalId"/> is the
/// earlier message's own external id (conversation and timestamp), so a message excluded from AI can be recognised and kept out of
/// every model request; it never reaches the prompt. <see cref="IsFromBot"/> marks a line a bot or an app sent, so it can be dropped
/// when the account stops reading such messages and is marked as such in the prompt. <see cref="SentUtc"/> is the send time when the
/// external id does not carry it (Telegram's id is a peer key and a number); <see cref="TryGetSentUtc"/> gives the send time from
/// either source, and a line without one is not used (the retention floor cannot be applied to it). The string form shows the
/// external id only.
/// </summary>
public sealed record ChatContextLine(string ExternalId, string SenderName, string Text, bool IsFromBot = false, DateTime? SentUtc = null)
{
    public bool TryGetSentUtc(out DateTime sentUtc)
    {
        if (SentUtc is { } known)
        {
            sentUtc = known;
            return true;
        }

        return ChatMessageId.TryGetSentUtc(ExternalId, out sentUtc);
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(ExternalId)).Append(" = ").Append(ExternalId);
        return true;
    }
}
