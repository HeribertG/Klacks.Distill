// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One message as a reader returned it; the body exists only in memory. A mail has a UID and no chat context. A chat message has
/// UID 0, its <see cref="ChatContext"/>, the parent timestamp <see cref="ThreadTs"/> when it sits in a thread (for the open link), and, only when its source may use AI, up to three earlier messages of the conversation in
/// <see cref="Context"/>; for a source without AI the reader gives at most the preview as <see cref="BodyText"/> and no context.
/// <see cref="ContentLabel"/> is the label key (<c>preview.*</c>) of a chat message without text, in every mode, for a template note
/// of a message that may not reach a model; it never goes into a prompt. <see cref="IsChatBacklog"/> marks a chat message from before
/// its account's backlog boundary, whose new reference counts against the backlog budget. <see cref="IsFromBot"/> marks a chat message a
/// bot or an app sent (its sender name is the bot's name, its address the bot user's or the bot's id), which is handled only while its
/// account still reads such messages. <see cref="InternetMessageId"/> is the normalised Message-ID of a mail
/// (<see cref="Services.InternetMessageIdRule"/>), null for a chat message or a mail without a usable one; it is mail metadata and,
/// like the texts, never part of the string form. <see cref="Authentication"/> holds the plain facts of a mail's authentication
/// headers (<see cref="MailAuthenticationFacts"/>), null for a chat message and for a message not read from a mailbox; it is never
/// stored and never part of the string form. <see cref="ReadStateAtCapture"/> is what the mailbox said about the message when it
/// was read (read, unread or gone; unknown when it was not asked, for every chat message and for a mail read again from the store);
/// it is written into the note, and so is <see cref="AnsweredAtCapture"/>, whether the mailbox showed it answered then. The string form shows external id, platform and chat context
/// only, never a text or a name.
/// </summary>
public sealed record SourceMessage(
    long Uid,
    string ExternalId,
    string SenderName,
    string SenderAddress,
    string Subject,
    DateTime ReceivedUtc,
    string BodyText,
    bool IsBulk,
    MessagePlatform Platform,
    ChatContext? ChatContext = null,
    IReadOnlyList<ChatContextLine>? Context = null,
    string? ThreadTs = null,
    string? ContentLabel = null,
    bool IsChatBacklog = false,
    bool IsFromBot = false,
    string? InternetMessageId = null,
    MailAuthenticationFacts? Authentication = null,
    SourceReadState ReadStateAtCapture = SourceReadState.Unknown,
    bool AnsweredAtCapture = false)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(ExternalId)).Append(" = ").Append(ExternalId)
            .Append(", ").Append(nameof(Platform)).Append(" = ").Append(Platform)
            .Append(", ").Append(nameof(ChatContext)).Append(" = ").Append(ChatContext);
        return true;
    }
}
