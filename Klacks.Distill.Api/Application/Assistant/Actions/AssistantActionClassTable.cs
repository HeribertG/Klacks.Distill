// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// Which actions run at once and which wait for the owner, per kind and direction (owner decision of 2026-12-02). Direct: fetch now,
/// a note no longer done, a note kept open; these only make a note more visible or read more mail. Everything else needs one
/// confirmation. Moving one direction to direct is one line here.
/// </summary>
public static class AssistantActionClassTable
{
    public static AssistantActionClass Of(AssistantActionKind kind, string? value) => kind switch
    {
        AssistantActionKind.FetchNow => AssistantActionClass.Direct,
        AssistantActionKind.NotesDone when value == AssistantActionDefaults.False => AssistantActionClass.Direct,
        AssistantActionKind.NotesKeptOpen when value == AssistantActionDefaults.True => AssistantActionClass.Direct,
        _ => AssistantActionClass.Confirm,
    };

    public static bool CanBeUndone(AssistantActionKind kind) => kind != AssistantActionKind.FetchNow;
}
