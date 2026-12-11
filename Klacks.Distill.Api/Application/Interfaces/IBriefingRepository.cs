// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Reads the new notes of the briefing and keeps the owner's last look at it. The notes are the open ones that may reach a model: never
/// a note excluded from AI, of an account in notify-only mode, expired, done or taken out of Open by its source.
/// </summary>
public interface IBriefingRepository
{
    Task<DateTime?> FindSeenUtcAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Stores the mark of the last look; a mark earlier than the stored one changes nothing.
    /// </summary>
    Task MarkSeenAsync(DateTime seenUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Counts the open notes written after <paramref name="sinceUtc"/>.
    /// </summary>
    Task<int> CountNewNotesAsync(DateTime sinceUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Lists at most <paramref name="take"/> open notes written after <paramref name="sinceUtc"/>: the urgent ones first (importance
    /// <see cref="Constants.BriefingDefaults.UrgentFromImportance"/> or more, or a deadline on <paramref name="today"/> or earlier),
    /// then the most important, then the newest.
    /// </summary>
    Task<IReadOnlyList<BriefingNote>> ListNewNotesAsync(DateTime sinceUtc, DateOnly today, int take, CancellationToken cancellationToken);
}
