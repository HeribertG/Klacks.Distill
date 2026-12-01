// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The filters of a model-facing note list. Every filter is optional and they combine with AND. <see cref="ReceivedSinceUtc"/> is
/// inclusive, <see cref="ReceivedBeforeUtc"/> exclusive. <see cref="Take"/> is cut to between one and
/// <see cref="AssistantDefaults.MaxListItems"/>.
/// </summary>
public sealed record AssistantNoteQuery
{
    public NoteStateFilter State { get; init; } = NoteStateFilter.Open;

    public int? MinImportance { get; init; }

    public NoteKind? Kind { get; init; }

    public Guid? AccountId { get; init; }

    public bool? HasDeadline { get; init; }

    public DateTime? ReceivedSinceUtc { get; init; }

    public DateTime? ReceivedBeforeUtc { get; init; }

    public NoteSort Sort { get; init; } = NoteSort.Importance;

    public int Take { get; init; } = AssistantDefaults.MaxListItems;
}
