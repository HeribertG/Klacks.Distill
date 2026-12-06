// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the server-side owner sessions. A new session is added in one transaction that first locks the owner row
/// (<see cref="OwnerSessionCheckConstraints.OwnerRowLockSql"/>) and re-reads the password hash: a password change holds the same row lock
/// while it stores the new hash and revokes the other sessions, so a sign-in checked against the old hash either commits before the
/// change (and is revoked by it) or sees the new hash and adds nothing. The session of the cookie a sign-in came with is revoked first in
/// the same transaction. Over the limit, the longest unused sessions are revoked in the
/// same transaction; a session restricted to the recovery way only ever pushes out restricted sessions, and is refused (nothing written)
/// when every place is taken by unrestricted ones, so repeated sign-ins on the recovery way never sign the owner's own devices out. A lookup by hash returns only a session active by <see cref="OwnerSession.ActiveAt"/>. Revocations write the time
/// once; only <see cref="DeleteEndedBeforeAsync"/> deletes rows.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class OwnerSessionRepository(DistillDbContext context) : IOwnerSessionRepository
{
    public async Task<bool> AddAsync(
        OwnerSession session, string verifiedPasswordHash, int maxActive, Guid? replacedSessionId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var storedHashes = await context.Database
            .SqlQueryRaw<string>(OwnerSessionCheckConstraints.OwnerRowLockSql, session.OwnerId)
            .ToListAsync(cancellationToken);
        if (storedHashes.Count != 1 || !string.Equals(storedHashes[0], verifiedPasswordHash, StringComparison.Ordinal))
        {
            return false;
        }

        var now = session.CreatedUtc;
        if (replacedSessionId is { } replaced)
        {
            await context.OwnerSessions
                .Where(OwnerSession.ActiveAt(now))
                .Where(active => active.Id == replaced)
                .ExecuteUpdateAsync(setters => setters.SetProperty(active => active.RevokedUtc, now), cancellationToken);
        }

        var active = await context.OwnerSessions
            .Where(OwnerSession.ActiveAt(now))
            .OrderBy(row => row.LastSeenUtc)
            .ThenBy(row => row.CreatedUtc)
            .Select(row => new { row.Id, row.RecoveryRestricted })
            .ToListAsync(cancellationToken);
        var surplus = active.Count - (maxActive - 1);
        if (surplus > 0)
        {
            var evictable = session.RecoveryRestricted ? active.Where(row => row.RecoveryRestricted).ToList() : active;
            if (evictable.Count < surplus)
            {
                return false;
            }

            var evicted = evictable.Take(surplus).Select(row => row.Id).ToList();
            await context.OwnerSessions
                .Where(active => evicted.Contains(active.Id))
                .ExecuteUpdateAsync(setters => setters.SetProperty(active => active.RevokedUtc, now), cancellationToken);
        }

        context.OwnerSessions.Add(session);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        context.Entry(session).State = EntityState.Detached;
        return true;
    }

    public Task<OwnerSession?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken) =>
        context.OwnerSessions.AsNoTracking()
            .Where(OwnerSession.ActiveAt(nowUtc))
            .FirstOrDefaultAsync(session => session.TokenHash == tokenHash, cancellationToken);

    public async Task TouchAsync(Guid id, DateTime seenUtc, DateTime idleExpiresUtc, DateTime seenBeforeUtc, CancellationToken cancellationToken) =>
        await context.OwnerSessions
            .Where(session => session.Id == id && session.RevokedUtc == null && session.LastSeenUtc < seenBeforeUtc)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(session => session.LastSeenUtc, seenUtc)
                    .SetProperty(session => session.IdleExpiresUtc, idleExpiresUtc),
                cancellationToken);

    public async Task<IReadOnlyList<OwnerSession>> ListActiveAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        await context.OwnerSessions.AsNoTracking()
            .Where(OwnerSession.ActiveAt(nowUtc))
            .OrderByDescending(session => session.LastSeenUtc)
            .ThenBy(session => session.Id)
            .ToListAsync(cancellationToken);

    public async Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken) =>
        await context.OwnerSessions
            .Where(OwnerSession.ActiveAt(revokedUtc))
            .Where(session => session.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, revokedUtc), cancellationToken) == 1;

    public async Task<bool> RenewAuthenticationAsync(Guid id, DateTime authenticatedUtc, bool byPasskey, CancellationToken cancellationToken) =>
        await context.OwnerSessions
            .Where(OwnerSession.ActiveAt(authenticatedUtc))
            .Where(session => session.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(session => session.AuthenticatedUtc, authenticatedUtc)
                    .SetProperty(session => session.PasskeyVerifiedUtc, session => byPasskey ? authenticatedUtc : session.PasskeyVerifiedUtc),
                cancellationToken) == 1;

    public Task<int> RevokeAllAsync(DateTime revokedUtc, CancellationToken cancellationToken) =>
        context.OwnerSessions
            .Where(session => session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, revokedUtc), cancellationToken);

    public Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        context.OwnerSessions
            .Where(session => session.RevokedUtc < cutoffUtc || session.IdleExpiresUtc < cutoffUtc || session.AbsoluteExpiresUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);
}
