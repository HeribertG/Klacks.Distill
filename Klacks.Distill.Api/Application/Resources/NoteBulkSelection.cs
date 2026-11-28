// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The list the owner sees when he asks to mark all shown notes done: the list filters and the tab, which must be Open or Stepped back
/// (done notes are done already; "All" would mix tabs).
/// </summary>
public sealed class NoteBulkSelection : NoteSelection
{
    [Required]
    [AllowedValues(NoteStateFilter.Open, NoteStateFilter.SteppedBack)]
    public NoteStateFilter? State { get; set; }
}
