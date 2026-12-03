// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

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

    [EnumDataType(typeof(StartGreetingMode))]
    public StartGreetingMode? StartGreeting { get; set; }
}
