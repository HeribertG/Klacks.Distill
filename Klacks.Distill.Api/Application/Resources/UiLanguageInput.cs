// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The language the web UI is shown in, reported so that the note language can follow it: a short language code.
/// </summary>
public sealed class UiLanguageInput
{
    [Required]
    [MaxLength(FieldLimits.LanguageLength)]
    [RegularExpression(DistillerDefaults.NoteLanguagePattern)]
    public string Language { get; set; } = string.Empty;
}
