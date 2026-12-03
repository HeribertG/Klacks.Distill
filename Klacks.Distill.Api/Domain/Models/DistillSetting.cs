// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Settings the owner changes in the web UI. A null value means "use the configuration" (<c>Distill:NoteLanguage</c>,
/// <c>Distill:DailyTokenBudget</c>, <c>Distill:PollIntervalMinutes</c>); a null <see cref="StartGreeting"/> means the default
/// (<see cref="StartGreetingMode.Model"/>). One row at most (<see cref="SingleRowIds.DistillSetting"/>).
/// </summary>
public class DistillSetting
{
    public int Id { get; set; }

    [MaxLength(FieldLimits.LanguageLength)]
    public string? NoteLanguage { get; set; }

    public int? DailyTokenBudget { get; set; }

    public bool AutoPollingEnabled { get; set; } = true;

    public int? PollIntervalMinutes { get; set; }

    public StartGreetingMode? StartGreeting { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
