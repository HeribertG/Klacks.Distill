// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Settings the owner changes in the web UI. A null value means "use the configuration" (<c>Distill:NoteLanguage</c>,
/// <c>Distill:DailyTokenBudget</c>, <c>Distill:PollIntervalMinutes</c>); a null <see cref="StartGreeting"/> means the default
/// (<see cref="StartGreetingMode.Model"/>). <see cref="NoteLanguageChosen"/> is true once the owner chose the note language himself
/// (through the assistant or a changed language in the settings); until then the note language follows the UI language the web UI
/// reports. <see cref="BriefingSentence"/> (default on) lets the distiller write the briefing sentence of a note; a null
/// <see cref="BriefingPauseHours"/> means the default pause after which the briefing is offered. One row at most (<see cref="SingleRowIds.DistillSetting"/>).
/// </summary>
public class DistillSetting
{
    public int Id { get; set; }

    [MaxLength(FieldLimits.LanguageLength)]
    public string? NoteLanguage { get; set; }

    public bool NoteLanguageChosen { get; set; }

    public int? DailyTokenBudget { get; set; }

    public bool AutoPollingEnabled { get; set; } = true;

    public int? PollIntervalMinutes { get; set; }

    public StartGreetingMode? StartGreeting { get; set; }

    public bool BriefingSentence { get; set; } = true;

    public int? BriefingPauseHours { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
