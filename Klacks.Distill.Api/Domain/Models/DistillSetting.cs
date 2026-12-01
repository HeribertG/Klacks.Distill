// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Settings the owner changes in the web UI. A null value means "use the configuration" (<c>Distill:NoteLanguage</c>,
/// <c>Distill:DailyTokenBudget</c>). One row at most (<see cref="SingleRowIds.DistillSetting"/>).
/// <see cref="AssistantPseudonymize"/> is the owner's switch for masking names, addresses, numbers and links in what the assistant
/// sends to a model; it is on unless the owner turned it off.
/// </summary>
public class DistillSetting
{
    public int Id { get; set; }

    [MaxLength(FieldLimits.LanguageLength)]
    public string? NoteLanguage { get; set; }

    public int? DailyTokenBudget { get; set; }

    public bool AssistantPseudonymize { get; set; } = true;

    public DateTime UpdatedUtc { get; set; }
}
