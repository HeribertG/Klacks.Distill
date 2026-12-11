// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One point of the briefing.
/// </summary>
/// <param name="MessageRefId">The id the note list keys the card by</param>
/// <param name="CreatedUtc">When the note was written</param>
/// <param name="Platform">Where the message came from</param>
/// <param name="SourceAccountId">The account the note came from; a click on the point filters the note list by it</param>
/// <param name="AccountName">The display name of the account</param>
/// <param name="SenderName">The sender's name as stored; the UI shows "someone" when it is empty</param>
/// <param name="Text">The briefing sentence, or the note's topic when there is none</param>
/// <param name="FromSentence">True when <paramref name="Text"/> is the briefing sentence, false when it is the topic</param>
/// <param name="Importance">The importance from 1 to 5</param>
/// <param name="Deadline">The note's deadline, or null</param>
/// <param name="Urgent">Important (4 or 5) or due today or earlier: the group shown first</param>
public sealed record BriefingPoint(
    Guid MessageRefId,
    DateTime CreatedUtc,
    MessagePlatform Platform,
    Guid SourceAccountId,
    string AccountName,
    string SenderName,
    string Text,
    bool FromSentence,
    int Importance,
    DateOnly? Deadline,
    bool Urgent);
