// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One row of the audit of the assistant's actions: what ran, from where, how it ended, which notes it actually changed and the value
/// before and after, all from the fixed domain of the kind (never note text, never model text, never a topic). Kept for the audit
/// retention time, not deleted with the assistant history. An entry that was undone names the entry of its undo.
/// </summary>
public class AssistantActionLogEntry
{
    public Guid Id { get; set; }

    public DateTime CreatedUtc { get; set; }

    public AssistantActionKind Kind { get; set; }

    public AssistantActionOrigin Origin { get; set; }

    public AssistantActionOutcome Outcome { get; set; }

    public short TargetCount { get; set; }

    public Guid[] TargetIds { get; set; } = [];

    [MaxLength(FieldLimits.AssistantActionValueLength)]
    public string? BeforeValue { get; set; }

    [MaxLength(FieldLimits.AssistantActionValueLength)]
    public string? AfterValue { get; set; }

    public Guid? UndoneBy { get; set; }
}
