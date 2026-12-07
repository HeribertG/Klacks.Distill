// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the owner's passkeys. A new passkey is added in one transaction that first locks the owner row
/// (<see cref="OwnerSessionCheckConstraints.OwnerRowLockSql"/>), so two registrations cannot pass the limit together and a reset that
/// removed the owner adds nothing; the registering session must still be active (a cancel of the recovery way that committed while the
/// request was on its way revoked it), and a known credential id is refused before the insert (and by the unique index). A passkey still
/// in its wait gets its waiting row in the same transaction. The use of a passkey is
/// one conditional update on its counter. A removal deletes the row and revokes every other active session in one transaction; for an
/// owner without the authenticator it first locks the owner row and keeps the last trusted passkey, so two parallel removals cannot
/// leave the internet mode without a second way in.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class OwnerPasskeyRepository(DistillDbContext context) : IOwnerPasskeyRepository
{
    public async Task<IReadOnlyList<OwnerPasskey>> ListAsync(CancellationToken cancellationToken) =>
        await context.OwnerPasskeys.AsNoTracking()
            .OrderBy(passkey => passkey.CreatedUtc)
            .ThenBy(passkey => passkey.Id)
            .ToListAsync(cancellationToken);

    public Task<OwnerPasskey?> FindByCredentialIdAsync(byte[] credentialId, CancellationToken cancellationToken) =>
        context.OwnerPasskeys.AsNoTracking().FirstOrDefaultAsync(passkey => passkey.CredentialId == credentialId, cancellationToken);

    public async Task<bool> AddAsync(OwnerPasskey passkey, int maxPasskeys, Guid sessionId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var owners = await context.Database
            .SqlQueryRaw<string>(OwnerSessionCheckConstraints.OwnerRowLockSql, SingleRowIds.OwnerAccount)
            .ToListAsync(cancellationToken);
        if (owners.Count != 1
            || !await context.OwnerSessions.Where(OwnerSession.ActiveAt(passkey.CreatedUtc)).AnyAsync(session => session.Id == sessionId, cancellationToken)
            || await context.OwnerPasskeys.CountAsync(cancellationToken) >= maxPasskeys
            || await context.OwnerPasskeys.AnyAsync(known => known.CredentialId == passkey.CredentialId, cancellationToken))
        {
            return false;
        }

        context.OwnerPasskeys.Add(passkey);
        PendingSecurityChange? waiting = null;
        if (passkey.UntrustedUntilUtc is { } untrustedUntilUtc)
        {
            waiting = new PendingSecurityChange
            {
                Id = Guid.NewGuid(),
                OwnerId = passkey.OwnerId,
                Kind = SignInEventKind.PasskeyAdded,
                TargetId = passkey.Id,
                RequestedUtc = passkey.CreatedUtc,
                EffectiveUtc = untrustedUntilUtc,
            };
            context.PendingSecurityChanges.Add(waiting);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        context.Entry(passkey).State = EntityState.Detached;
        if (waiting is not null)
        {
            context.Entry(waiting).State = EntityState.Detached;
        }

        return true;
    }

    public async Task<bool> RecordUseAsync(
        Guid id, long expectedSignCount, long newSignCount, DateTime usedUtc, CancellationToken cancellationToken) =>
        await context.OwnerPasskeys
            .Where(passkey => passkey.Id == id && passkey.SignCount == expectedSignCount)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(passkey => passkey.SignCount, newSignCount)
                    .SetProperty(passkey => passkey.LastUsedUtc, usedUtc),
                cancellationToken) == 1;

    public async Task<bool> RenameAsync(Guid id, string label, CancellationToken cancellationToken) =>
        await context.OwnerPasskeys
            .Where(passkey => passkey.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(passkey => passkey.Label, label), cancellationToken) == 1;

    public async Task<PasskeyRemoval> RemoveAsync(
        Guid id, DateTime removedUtc, Guid keptSessionId, bool keepOneTrusted, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (keepOneTrusted)
        {
            await context.Database
                .SqlQueryRaw<string>(OwnerSessionCheckConstraints.OwnerRowLockSql, SingleRowIds.OwnerAccount)
                .ToListAsync(cancellationToken);
            var othersTrusted = await context.OwnerPasskeys.AnyAsync(
                passkey => passkey.Id != id && (passkey.UntrustedUntilUtc == null || passkey.UntrustedUntilUtc <= removedUtc),
                cancellationToken);
            if (!othersTrusted)
            {
                return await context.OwnerPasskeys.AnyAsync(passkey => passkey.Id == id, cancellationToken)
                    ? PasskeyRemoval.LastWayIn
                    : PasskeyRemoval.NotFound;
            }
        }

        if (await context.OwnerPasskeys.Where(passkey => passkey.Id == id).ExecuteDeleteAsync(cancellationToken) != 1)
        {
            return PasskeyRemoval.NotFound;
        }

        await context.PendingSecurityChanges.Where(change => change.TargetId == id).ExecuteDeleteAsync(cancellationToken);
        await context.OwnerSessions
            .Where(session => session.Id != keptSessionId && session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, removedUtc), cancellationToken);
        await context.OwnerSessions
            .Where(session => session.Id == keptSessionId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.PasskeyVerifiedUtc, (DateTime?)null), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return PasskeyRemoval.Removed;
    }
}
