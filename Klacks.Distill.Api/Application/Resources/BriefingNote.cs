// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One new open note as the briefing reads it: only notes that may reach a model (not excluded from AI, account in Distill mode, not
/// expired) and only the fields a briefing point needs. The string form shows the id only, never a text.
/// </summary>
/// <param name="MessageRefId">The id of the message reference the note belongs to; the card's key in the note list</param>
/// <param name="CreatedUtc">When the note was written</param>
/// <param name="Platform">Where the message came from</param>
/// <param name="SourceAccountId">The account the note came from; the account filter of the note list</param>
/// <param name="AccountName">The display name the owner gave the account</param>
/// <param name="SenderName">The sender's name as stored; may be empty for a chat message</param>
/// <param name="Topic">The note's title, the fallback of the sentence</param>
/// <param name="Briefing">The secretary sentence, or null for an older note or with the sentence switched off</param>
/// <param name="Importance">The importance from 1 to 5</param>
/// <param name="Deadline">The note's deadline, or null</param>
public sealed record BriefingNote(
    Guid MessageRefId,
    DateTime CreatedUtc,
    MessagePlatform Platform,
    Guid SourceAccountId,
    string AccountName,
    string SenderName,
    string Topic,
    string? Briefing,
    int Importance,
    DateOnly? Deadline)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(MessageRefId)).Append(" = ").Append(MessageRefId);
        return true;
    }
}
