// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The stored facts that decide the state of a note: the owner's two facts, what the source said, the account's two switches and
/// whether the note holds an expected action or a deadline.
/// </summary>
/// <param name="DoneUtc">When the owner marked the note done; null when not done</param>
/// <param name="KeptOpenUtc">When the owner chose to keep it open; null when not</param>
/// <param name="SourceReadState">What a pass last saw in the source</param>
/// <param name="StepBackWhenRead">The account's switch "Gelesene Meldungen zurücktreten lassen"</param>
/// <param name="ExpectedAction">What the recipient is expected to do; null when nothing</param>
/// <param name="Deadline">The deadline of the note; null when none</param>
/// <param name="SourceAnswered">Whether a pass saw the message answered in the source (IMAP <c>\Answered</c> for mail; a later
/// message or reply of the owner for Telegram and Slack, feature F37)</param>
/// <param name="StepBackWhenAnswered">The account's switch "Beantwortete Notizen automatisch erledigen"</param>
public sealed record NoteStateFacts(
    DateTime? DoneUtc,
    DateTime? KeptOpenUtc,
    SourceReadState SourceReadState,
    bool StepBackWhenRead,
    string? ExpectedAction,
    DateOnly? Deadline,
    bool SourceAnswered = false,
    bool StepBackWhenAnswered = true);
