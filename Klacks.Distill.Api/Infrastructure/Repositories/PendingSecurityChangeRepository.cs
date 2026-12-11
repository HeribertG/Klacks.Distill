// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the announced protected changes. An announcement runs in one transaction that first locks the owner row
/// (<see cref="OwnerSessionCheckConstraints.OwnerRowLockSql"/>), so two requests announce once and an owner removed by a reset gets
/// none, and that checks the asking session is still active, so a request that was on its way while a cancel committed writes nothing; the unique index of kind and target backs that. A use deletes the released row in one conditional statement. The cancel
/// takes the same owner row lock and then deletes every row, the passkeys still in their wait and revokes the restricted sessions in one
/// transaction, so an announcement or a passkey registration that runs at the same time cannot outlast it. A reminder marks its stage
/// with a conditional update (the change still waits) and writes its row of the sign-in log in the same transaction: the update holds
/// the row lock, so a cancel either ran before (no row, no reminder) or waits until the reminder is committed. A cancel by a sign-in
/// first writes what it cancels as notices of the new session (<see cref="SignInCancelNotice"/>), inside the same transaction, and
/// drops the notices of sessions no longer active (sessions are revoked, never deleted, so the cascade alone would keep them).
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class PendingSecurityChangeRepository(DistillDbContext context) : IPendingSecurityChangeRepository
{
    public async Task<AnnouncedSecurityChange?> AnnounceAsync(
        SignInEventKind kind, Guid targetId, Guid sessionId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database
            .SqlQueryRaw<string>(OwnerSessionCheckConstraints.OwnerRowLockSql, SingleRowIds.OwnerAccount)
            .ToListAsync(cancellationToken);
        if (!await context.OwnerSessions.Where(OwnerSession.ActiveAt(nowUtc)).AnyAsync(session => session.Id == sessionId, cancellationToken))
        {
            return null;
        }

        var rows = context.PendingSecurityChanges.Where(change => change.Kind == kind && change.TargetId == targetId);
        var open = await rows.AsNoTracking().Where(PendingSecurityChange.OpenAt(nowUtc)).FirstOrDefaultAsync(cancellationToken);
        if (open is not null)
        {
            return new AnnouncedSecurityChange(open.EffectiveUtc, false);
        }

        await rows.ExecuteDeleteAsync(cancellationToken);
        var change = new PendingSecurityChange
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            Kind = kind,
            TargetId = targetId,
            RequestedUtc = nowUtc,
            EffectiveUtc = nowUtc.AddHours(RecoveryRestrictionDefaults.WaitHours),
        };
        context.PendingSecurityChanges.Add(change);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        context.Entry(change).State = EntityState.Detached;
        return new AnnouncedSecurityChange(change.EffectiveUtc, true);
    }

    public Task<bool> IsReleasedAsync(SignInEventKind kind, Guid targetId, DateTime nowUtc, CancellationToken cancellationToken) =>
        context.PendingSecurityChanges.AsNoTracking()
            .Where(PendingSecurityChange.ReleasedAt(nowUtc))
            .AnyAsync(change => change.Kind == kind && change.TargetId == targetId, cancellationToken);

    public async Task<bool> ConsumeAsync(SignInEventKind kind, Guid targetId, DateTime nowUtc, CancellationToken cancellationToken) =>
        await context.PendingSecurityChanges
            .Where(PendingSecurityChange.ReleasedAt(nowUtc))
            .Where(change => change.Kind == kind && change.TargetId == targetId)
            .ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task<IReadOnlyList<PendingSecurityChange>> ListWaitingAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        await context.PendingSecurityChanges.AsNoTracking()
            .Where(change => change.EffectiveUtc > nowUtc)
            .OrderBy(change => change.EffectiveUtc)
            .ThenBy(change => change.Id)
            .ToListAsync(cancellationToken);

    public async Task<bool> RemindAsync(Guid id, short stage, SignInEvent reminder, DateTime nowUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var marked = await context.PendingSecurityChanges
            .Where(change => change.Id == id && change.RemindersSent < stage && change.EffectiveUtc > nowUtc)
            .ExecuteUpdateAsync(setters => setters.SetProperty(change => change.RemindersSent, stage), cancellationToken) == 1;
        if (!marked)
        {
            return false;
        }

        context.SignInEvents.Add(reminder);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            context.Entry(reminder).State = EntityState.Detached;
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<PendingSecurityChange>> ListOpenAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        await context.PendingSecurityChanges.AsNoTracking()
            .Where(PendingSecurityChange.OpenAt(nowUtc))
            .Where(change => change.Kind != SignInEventKind.PasskeyAdded || change.EffectiveUtc > nowUtc)
            .OrderBy(change => change.EffectiveUtc)
            .ThenBy(change => change.Id)
            .ToListAsync(cancellationToken);

    public async Task<int> CancelAllAsync(DateTime nowUtc, Guid? noticeSessionId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database
            .SqlQueryRaw<string>(OwnerSessionCheckConstraints.OwnerRowLockSql, SingleRowIds.OwnerAccount)
            .ToListAsync(cancellationToken);
        if (noticeSessionId is { } sessionId)
        {
            await WriteNoticesAsync(sessionId, nowUtc, cancellationToken);
        }

        var changes = await context.PendingSecurityChanges
            .Where(PendingSecurityChange.OpenAt(nowUtc))
            .CountAsync(change => change.Kind != SignInEventKind.PasskeyAdded, cancellationToken);
        await context.PendingSecurityChanges.ExecuteDeleteAsync(cancellationToken);
        var passkeys = await context.OwnerPasskeys
            .Where(passkey => passkey.UntrustedUntilUtc != null && passkey.UntrustedUntilUtc > nowUtc)
            .ExecuteDeleteAsync(cancellationToken);
        var sessions = await context.OwnerSessions
            .Where(OwnerSession.ActiveAt(nowUtc))
            .Where(session => session.RecoveryRestricted)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, nowUtc), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return changes + passkeys + sessions;
    }

    private async Task WriteNoticesAsync(Guid sessionId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var active = context.OwnerSessions.Where(OwnerSession.ActiveAt(nowUtc)).Select(session => session.Id);
        await context.SignInCancelNotices.Where(notice => !active.Contains(notice.SessionId)).ExecuteDeleteAsync(cancellationToken);
        var changes = await context.PendingSecurityChanges
            .AsNoTracking()
            .Where(PendingSecurityChange.OpenAt(nowUtc))
            .Where(change => change.Kind != SignInEventKind.PasskeyAdded || change.EffectiveUtc > nowUtc)
            .Select(change => new { change.Kind, change.RequestedUtc, change.EffectiveUtc })
            .ToListAsync(cancellationToken);
        var restricted = await context.OwnerSessions
            .AsNoTracking()
            .Where(OwnerSession.ActiveAt(nowUtc))
            .Where(session => session.RecoveryRestricted && session.Id != sessionId)
            .Select(session => session.CreatedUtc)
            .ToListAsync(cancellationToken);
        var notices = changes
            .Select(change => Notice(sessionId, change.Kind, change.RequestedUtc, change.EffectiveUtc, nowUtc))
            .Concat(restricted.Select(signedInUtc => Notice(sessionId, SignInEventKind.SignIn, signedInUtc, null, nowUtc)))
            .ToList();
        if (notices.Count == 0)
        {
            return;
        }

        context.SignInCancelNotices.AddRange(notices);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static SignInCancelNotice Notice(Guid sessionId, SignInEventKind kind, DateTime requestedUtc, DateTime? effectiveUtc, DateTime nowUtc) =>
        new()
        {
            Id = Guid.NewGuid(),
            SessionId = sessionId,
            Kind = kind,
            RequestedUtc = requestedUtc,
            EffectiveUtc = effectiveUtc,
            CancelledUtc = nowUtc,
        };
}
