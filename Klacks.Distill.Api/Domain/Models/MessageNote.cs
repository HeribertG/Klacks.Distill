// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The distilled note of one message reference. <see cref="WithoutAi"/> marks a fixed-template note of a source or message without AI;
/// <see cref="GistKind"/> says what the gist is (a model's summary exactly when <see cref="WithoutAi"/> is false).
/// The state facts (<see cref="DoneUtc"/>, <see cref="KeptOpenUtc"/> by the owner; the three <c>Source…</c> facts by a pass) decide the computed state (<see cref="Services.NoteStateRule"/>).
/// <see cref="Notice"/> is a fact the UI shows as a badge (restricted preview, deleted by the sender, disappearing or view-once); None
/// for every other note. <see cref="Briefing"/> is the one secretary sentence the distiller wrote in the same call as the note (null for a
/// note without AI, an older note, or when the owner switched the sentence off); the briefing falls back to the topic without it.
/// </summary>
public class MessageNote
{
    public Guid Id { get; set; }

    public Guid MessageRefId { get; set; }

    [MaxLength(FieldLimits.TopicLength)]
    public string Topic { get; set; } = string.Empty;

    [MaxLength(FieldLimits.GistLength)]
    public string Gist { get; set; } = string.Empty;

    [MaxLength(FieldLimits.GistLength)]
    public string? ExpectedAction { get; set; }

    public DateOnly? Deadline { get; set; }

    public int Importance { get; set; }

    public NoteKind Kind { get; set; } = NoteKind.Notification;

    [MaxLength(FieldLimits.ReasonLength)]
    public string Reason { get; set; } = string.Empty;

    [MaxLength(FieldLimits.BriefingLength)]
    public string? Briefing { get; set; }

    [MaxLength(FieldLimits.LanguageLength)]
    public string Language { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public DateTime ExpiresUtc { get; set; }

    public bool WithoutAi { get; set; }

    public NoteGistKind GistKind { get; set; } = NoteGistKind.Summary;

    public NoteNotice Notice { get; set; } = NoteNotice.None;

    public DateTime? DoneUtc { get; set; }

    public DateTime? KeptOpenUtc { get; set; }

    public SourceReadState SourceReadState { get; set; } = SourceReadState.Unknown;

    public DateTime? SourceReadUtc { get; set; }

    public DateTime? SourceCheckedUtc { get; set; }

    public bool SourceAnswered { get; set; }
}