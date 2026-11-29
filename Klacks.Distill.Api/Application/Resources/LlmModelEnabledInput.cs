// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The owner's switch of one model.
/// </summary>
/// <param name="IsEnabled">Whether the model may be used; required (a missing or null value is refused)</param>
public sealed class LlmModelEnabledInput
{
    [Required]
    public bool? IsEnabled { get; set; }
}
