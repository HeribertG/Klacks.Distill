// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What one run of the retention purge did. Counts only.
/// </summary>
/// <param name="NotesDeleted">Note rows deleted (by cascade with their reference, or on their own when the reference stays bare)</param>
/// <param name="ReferencesRemoved">Reference rows deleted</param>
/// <param name="ReferencesBared">Reference rows kept as bare references (ids and times only)</param>
public sealed record NotePurgeResult(int NotesDeleted, int ReferencesRemoved, int ReferencesBared)
{
    public static NotePurgeResult None { get; } = new(0, 0, 0);

    public bool IsEmpty => NotesDeleted == 0 && ReferencesRemoved == 0 && ReferencesBared == 0;

    public static NotePurgeResult operator +(NotePurgeResult left, NotePurgeResult right) => new(
        left.NotesDeleted + right.NotesDeleted,
        left.ReferencesRemoved + right.ReferencesRemoved,
        left.ReferencesBared + right.ReferencesBared);
}
