// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// One note as the assistant model may see it: the fields the owner released (note id, received time, platform, account display name,
/// sender, subject, topic, gist, expected action, deadline, importance, kind, reason, state, verified service key) and nothing else;
/// no external id, message id, link, host or user name of an account. <see cref="Gist"/> is null with <see cref="GistWithheld"/> set
/// when the gist is a preview of the other person's message. <see cref="ServiceKey"/> is set only for a verified service. The string
/// form shows the id and the kinds, never a text.
/// </summary>
/// <param name="Id">The id of the message reference the note belongs to</param>
/// <param name="ReceivedUtc">When the message was received</param>
/// <param name="Platform">Where the message came from</param>
/// <param name="AccountName">The display name the owner gave the account</param>
/// <param name="SenderName">The sender's name as stored</param>
/// <param name="SenderAddress">The sender's address as stored</param>
/// <param name="Subject">The subject as stored</param>
/// <param name="Topic">The note's title</param>
/// <param name="Gist">The note's summary, or null when it is withheld</param>
/// <param name="GistWithheld">True when the gist was left out because it is a preview of the original message</param>
/// <param name="ExpectedAction">What the recipient is expected to do, or null</param>
/// <param name="Deadline">The note's deadline, or null</param>
/// <param name="Importance">The importance from 1 to 5</param>
/// <param name="Kind">Request, reply or notification</param>
/// <param name="Reason">Why the note got its importance</param>
/// <param name="State">Open, SteppedBack (shown to the owner as done with the mark "read" or "moved") or Done</param>
/// <param name="ServiceKey">The key of the verified service the mail came from, or null</param>
public sealed record AssistantNoteItem(
    Guid Id,
    DateTime ReceivedUtc,
    MessagePlatform Platform,
    string AccountName,
    string SenderName,
    string SenderAddress,
    string Subject,
    string Topic,
    string? Gist,
    bool GistWithheld,
    string? ExpectedAction,
    DateOnly? Deadline,
    int Importance,
    NoteKind Kind,
    string Reason,
    NoteState State,
    string? ServiceKey)
{
    private const string Assignment = " = ";
    private const string Separator = ", ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(Assignment).Append(Id).Append(Separator);
        builder.Append(nameof(Platform)).Append(Assignment).Append(Platform).Append(Separator);
        builder.Append(nameof(Kind)).Append(Assignment).Append(Kind).Append(Separator);
        builder.Append(nameof(State)).Append(Assignment).Append(State);
        return true;
    }
}
