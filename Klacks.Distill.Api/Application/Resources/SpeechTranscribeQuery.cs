// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The query of a transcription request: the language of the speech, one of <see cref="SpeechRules.Languages"/>, in lower case. It is
/// validated by hand from the query string and not bound by the framework, because a framework binding would read a form body
/// (a multipart or form-encoded content type) before the content type is refused with 415.
/// </summary>
public sealed class SpeechTranscribeQuery
{
    [Required]
    [RegularExpression(SpeechRules.LanguagePattern)]
    public string Language { get; set; } = string.Empty;
}
