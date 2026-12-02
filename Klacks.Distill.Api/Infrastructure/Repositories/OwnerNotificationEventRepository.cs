// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the event ledger and the two dispatch columns of the settings row (last sent, next attempt). A reservation marks the due,
/// unreported rows of the kinds that follow the schedule (<see cref="OwnerNotificationKindRules.FollowsSchedule"/>) as reported and
/// moves the last-sent time to now in one transaction; a revert puts both back in one transaction. The rows are locked while they
/// are claimed, so two reservations never claim the same row.
/// </summary>
/// <param name="context">Database context of the current scope</param>
/// <param name="timeProvider">Names now for a settings row this repository has to create</param>
public sealed class OwnerNotificationEventRepository(DistillDbContext context, TimeProvider timeProvider) : IOwnerNotificationEventRepository
{
    private static readonly short[] ScheduledKinds = Enum.GetValues<OwnerNotificationKind>()
        .Where(OwnerNotificationKindRules.FollowsSchedule)
        .Select(kind => (short)kind)
        .ToArray();

    public async Task<IReadOnlyList<OwnerNotificationEvent>> ListOpenAsync(CancellationToken cancellationToken) =>
        await context.OwnerNotificationEvents.AsNoTracking()
            .Where(row => row.ResolvedUtc == null)
            .OrderBy(row => row.ConditionSinceUtc).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(IReadOnlyList<OwnerNotificationEvent> rows, CancellationToken cancellationToken)
    {
        context.OwnerNotificationEvents.AddRange(rows);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task ResolveAsync(IReadOnlyList<Guid> ids, DateTime resolvedUtc, CancellationToken cancellationToken)
    {
        var idList = ids.ToList();
        await context.OwnerNotificationEvents
            .Where(row => idList.Contains(row.Id) && row.ResolvedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.ResolvedUtc, (DateTime?)resolvedUtc), cancellationToken);
    }

    public async Task<OwnerNotificationReservation> ReserveDueAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var ids = await context.Database
            .SqlQuery<Guid>(
                $"SELECT id AS \"Value\" FROM owner_notification_event WHERE resolved_utc IS NULL AND reported_utc IS NULL AND due_utc <= {nowUtc} AND kind = ANY({ScheduledKinds}) ORDER BY id FOR UPDATE")
            .ToListAsync(cancellationToken);
        if (ids.Count == 0)
        {
            return OwnerNotificationReservation.Empty;
        }

        await OwnerNotificationSettingRow.EnsureAsync(context, nowUtc, cancellationToken);
        var previousLastSentUtc = await context.OwnerNotificationSettings
            .Where(setting => setting.Id == SingleRowIds.OwnerNotificationSetting)
            .Select(setting => setting.LastSentUtc)
            .SingleAsync(cancellationToken);
        await context.OwnerNotificationEvents
            .Where(row => ids.Contains(row.Id))
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.ReportedUtc, (DateTime?)nowUtc), cancellationToken);
        await context.OwnerNotificationSettings
            .Where(setting => setting.Id == SingleRowIds.OwnerNotificationSetting)
            .ExecuteUpdateAsync(setters => setters.SetProperty(setting => setting.LastSentUtc, (DateTime?)nowUtc), cancellationToken);
        var rows = await context.OwnerNotificationEvents.AsNoTracking()
            .Where(row => ids.Contains(row.Id))
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new OwnerNotificationReservation(rows, previousLastSentUtc);
    }

    public async Task RevertReservationAsync(
        OwnerNotificationReservation reservation, DateTime? nextAttemptUtc, CancellationToken cancellationToken)
    {
        if (reservation.Rows.Count == 0)
        {
            return;
        }

        var ids = reservation.Rows.Select(row => row.Id).ToList();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.OwnerNotificationEvents
            .Where(row => ids.Contains(row.Id) && row.ResolvedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.ReportedUtc, (DateTime?)null), cancellationToken);
        await context.OwnerNotificationSettings
            .Where(setting => setting.Id == SingleRowIds.OwnerNotificationSetting)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(setting => setting.LastSentUtc, reservation.PreviousLastSentUtc)
                    .SetProperty(setting => setting.NextAttemptUtc, nextAttemptUtc),
                cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SaveNextAttemptAsync(DateTime? nextAttemptUtc, CancellationToken cancellationToken)
    {
        await OwnerNotificationSettingRow.EnsureAsync(context, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
        await context.OwnerNotificationSettings
            .Where(setting => setting.Id == SingleRowIds.OwnerNotificationSetting)
            .ExecuteUpdateAsync(setters => setters.SetProperty(setting => setting.NextAttemptUtc, nextAttemptUtc), cancellationToken);
    }

    public Task<int> DeleteResolvedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        context.OwnerNotificationEvents
            .Where(row => row.ResolvedUtc != null && row.ResolvedUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);
}
