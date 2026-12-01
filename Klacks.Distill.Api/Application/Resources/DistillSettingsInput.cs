// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

public sealed class DistillSettingsInput
{
    [Required]
    [MaxLength(FieldLimits.LanguageLength)]
    [RegularExpression(DistillerDefaults.NoteLanguagePattern)]
    public string NoteLanguage { get; set; } = string.Empty;

    [Required]
    [Range(DistillSettingLimits.MinDailyTokenBudget, DistillSettingLimits.MaxDailyTokenBudget)]
    public int? DailyTokenBudget { get; set; }

    /// <summary>
    /// The switch for masking in the assistant's model requests. Null (not sent) keeps the stored value, so a client that does not know
    /// the switch never turns it off by saving the other settings.
    /// </summary>
    public bool? AssistantPseudonymize { get; set; }
}
