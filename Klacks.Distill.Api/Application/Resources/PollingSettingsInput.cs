// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

public sealed class PollingSettingsInput
{
    [Required]
    public bool? AutoPollingEnabled { get; set; }

    [Required]
    [Range(DistillSettingLimits.MinPollIntervalMinutes, DistillSettingLimits.MaxPollIntervalMinutes)]
    public int? PollIntervalMinutes { get; set; }
}
