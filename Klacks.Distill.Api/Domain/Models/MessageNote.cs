// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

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

    [MaxLength(FieldLimits.LanguageLength)]
    public string Language { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public DateTime ExpiresUtc { get; set; }
}