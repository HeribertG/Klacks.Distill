// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A row of <c>speech_glossary_entry</c>: a name the owner added to the name list of the speech input, with the ways the recognition
/// mishears it (at most <see cref="SpeechGlossaryLimits.MaxMishearings"/>, each a whole word or phrase). The handlers refuse a term that
/// is already in the list without regard to letter case (no database index: one owner, so a race only makes a harmless twin). The list stays on this server; only the terms may go to the owner's default model with the AI correction.
/// </summary>
public class SpeechGlossaryEntry
{
    public Guid Id { get; set; }

    [MaxLength(SpeechGlossaryLimits.MaxTermLength)]
    public string Term { get; set; } = string.Empty;

    public List<string> Mishearings { get; set; } = [];

    public DateTime CreatedUtc { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
