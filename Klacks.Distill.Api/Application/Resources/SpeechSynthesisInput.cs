// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a synthesis request: one sentence and its language. It is validated by hand from the bounded body and not bound by the
/// framework, so the content type and the size are refused before anything is read. A broken or over-long value is refused with the
/// field name and the rule, never with the text.
/// </summary>
public sealed class SpeechSynthesisInput
{
    [Required]
    [MaxLength(SpeechSynthesisRules.MaxTextChars)]
    public string Text { get; set; } = string.Empty;

    [Required]
    [RegularExpression(SpeechRules.LanguagePattern)]
    public string Language { get; set; } = string.Empty;
}
