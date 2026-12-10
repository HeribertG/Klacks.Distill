// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A new or changed entry of the name list.
/// </summary>
/// <param name="Term">The name as it is written, at most <see cref="SpeechGlossaryLimits.MaxTermLength"/> characters</param>
/// <param name="Mishearings">The ways the recognition mishears it, at most <see cref="SpeechGlossaryLimits.MaxMishearings"/>, each at
/// most <see cref="SpeechGlossaryLimits.MaxTermLength"/> characters; null is none</param>
public sealed class SpeechGlossaryEntryInput
{
    [Required]
    [MaxLength(SpeechGlossaryLimits.MaxTermLength)]
    public string? Term { get; set; }

    [MaxLength(SpeechGlossaryLimits.MaxMishearings)]
    public List<string>? Mishearings { get; set; }
}
