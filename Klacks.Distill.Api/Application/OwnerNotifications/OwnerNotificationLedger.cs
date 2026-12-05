// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.Extensions.Logging;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// Keeps the event ledger in step with what the detector sees (gone rows are resolved before new ones are added; a new row that meets
/// an open row of the same kind and key written meanwhile is dropped by the store, not an error). A condition without an open row starts one (first seen now, due after
/// the condition's delay); an open row without its condition is resolved now, whether or not it was ever sent; an open row with its
/// condition stays as it is, so its first-seen time is the "since" of a fetch failure and a reported row is not reported again. A
/// condition that returns after its row was resolved starts a new row. A security alert is no condition: the ledger leaves it to the
/// security alert detector and the dispatcher. Resolved rows older than the retention are deleted.
/// </summary>
/// <param name="events">The event ledger</param>
/// <param name="logger">Receives the counts of a reconcile at debug level</param>
public sealed class OwnerNotificationLedger(IOwnerNotificationEventRepository events, ILogger<OwnerNotificationLedger> logger)
{
    /// <param name="conditions">What the detector sees now, as read in full (a failed read must not reach this call)</param>
    /// <param name="nowUtc">The current instant</param>
    public async Task ReconcileAsync(
        IReadOnlyList<OwnerNotificationCondition> conditions, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var wanted = conditions
            .GroupBy(condition => (condition.Kind, condition.SubjectKey))
            .ToDictionary(group => group.Key, group => group.First());
        var open = await events.ListOpenAsync(cancellationToken);
        var openKeys = open.Select(row => (row.Kind, row.SubjectKey)).ToHashSet();

        var created = wanted
            .Where(entry => !openKeys.Contains(entry.Key))
            .Select(entry => new OwnerNotificationEvent
            {
                Id = Guid.NewGuid(),
                Kind = entry.Value.Kind,
                SubjectKey = entry.Value.SubjectKey,
                ConditionSinceUtc = nowUtc,
                DueUtc = nowUtc + entry.Value.DueAfter,
            })
            .ToList();
        var gone = open
            .Where(row => !OwnerNotificationKindRules.IsSecurityAlert(row.Kind) && !wanted.ContainsKey((row.Kind, row.SubjectKey)))
            .Select(row => row.Id)
            .ToList();

        if (gone.Count > 0)
        {
            await events.ResolveAsync(gone, nowUtc, cancellationToken);
        }

        if (created.Count > 0)
        {
            await events.AddAsync(created, cancellationToken);
        }

        var deleted = await events.DeleteResolvedBeforeAsync(nowUtc.AddDays(-OwnerNotificationRules.EventRetentionDays), cancellationToken);
        logger.LogDebug(
            "Owner notification ledger reconciled ({Created} new, {Resolved} resolved, {Deleted} deleted)", created.Count, gone.Count, deleted);
    }
}
