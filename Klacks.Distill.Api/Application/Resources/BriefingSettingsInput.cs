// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

public sealed class BriefingSettingsInput
{
    [Required]
    public bool? SentenceEnabled { get; set; }

    [Required]
    [Range(BriefingDefaults.MinPauseHours, BriefingDefaults.MaxPauseHours)]
    public int? PauseHours { get; set; }
}
