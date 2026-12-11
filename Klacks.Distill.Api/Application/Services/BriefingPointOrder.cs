// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Turns the chosen notes into briefing points: the sentence when there is one, otherwise the topic; urgent (importance 4 or 5, or a
/// deadline today or earlier) first, then by sender so the points of one person stand together, then newest first. The sender name
/// (cut to <see cref="BriefingDefaults.SenderChars"/>) and the topic lose their format characters (bidirectional controls) like a
/// name, so neither can reorder the line it stands in.
/// </summary>
internal static class BriefingPointOrder
{
    /// <param name="notes">The chosen notes</param>
    /// <param name="today">The installation's day</param>
    internal static IReadOnlyList<BriefingPoint> Arrange(IReadOnlyList<BriefingNote> notes, DateOnly today) =>
        notes
            .Select(note => new BriefingPoint(
                note.MessageRefId,
                note.CreatedUtc,
                note.Platform,
                note.SourceAccountId,
                note.AccountName,
                TextSanitizer.CleanName(note.SenderName, BriefingDefaults.SenderChars),
                note.Briefing ?? TextSanitizer.CleanName(note.Topic, FieldLimits.TopicLength),
                note.Briefing is not null,
                note.Importance,
                note.Deadline,
                note.Importance >= BriefingDefaults.UrgentFromImportance || note.Deadline <= today))
            .OrderByDescending(point => point.Urgent)
            .ThenBy(point => point.SenderName, StringComparer.InvariantCultureIgnoreCase)
            .ThenByDescending(point => point.CreatedUtc)
            .ThenBy(point => point.MessageRefId)
            .ToList();
}
