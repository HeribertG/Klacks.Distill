// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Body of "mark all shown done": the filters and tab of the list as shown, and the number of notes the UI showed for them (the
/// count of the tab over all pages), so that a list that changed meanwhile is never marked blindly.
/// </summary>
public sealed class MarkShownNotesDoneInput
{
    [Required]
    public NoteBulkSelection? Filter { get; set; }

    [Required]
    [Range(NoteStateLimits.MinBulkDoneCount, NoteStateLimits.MaxBulkDoneCount)]
    public int? Count { get; set; }
}
