// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The session store of the handler tests. <see cref="StoredPasswordHash"/> stands in for the owner row the database locks, so a test
/// can make the password change win the race between the check and the insert. <see cref="Touches"/> counts the writes of the last use.
/// </summary>
internal sealed class InMemoryOwnerSessionRepository : IOwnerSessionRepository
{
    internal List<OwnerSession> Rows { get; } = [];

    internal Func<string?> StoredPasswordHash { get; set; } = () => null;

    internal int Touches { get; private set; }

    public Task<bool> AddAsync(
        OwnerSession session, string verifiedPasswordHash, int maxActive, Guid? replacedSessionId, CancellationToken cancellationToken)
    {
        if (StoredPasswordHash() != verifiedPasswordHash)
        {
            return Task.FromResult(false);
        }

        var active = Rows
            .Where(row => row.Id != replacedSessionId && row.IsActiveAt(session.CreatedUtc))
            .OrderBy(row => row.LastSeenUtc)
            .ThenBy(row => row.CreatedUtc)
            .ToList();
        var surplus = active.Count - (maxActive - 1);
        var evictable = session.RecoveryRestricted ? active.Where(row => row.RecoveryRestricted).ToList() : active;
        if (surplus > 0 && evictable.Count < surplus)
        {
            return Task.FromResult(false);
        }

        foreach (var replaced in Rows.Where(row => row.Id == replacedSessionId && row.IsActiveAt(session.CreatedUtc)))
        {
            replaced.RevokedUtc = session.CreatedUtc;
        }

        foreach (var evicted in evictable.Take(Math.Max(surplus, 0)))
        {
            evicted.RevokedUtc = session.CreatedUtc;
        }

        Rows.Add(session);
        return Task.FromResult(true);
    }

    public Task<OwnerSession?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.FirstOrDefault(row => row.TokenHash == tokenHash && row.IsActiveAt(nowUtc)));

    public Task TouchAsync(Guid id, DateTime seenUtc, DateTime idleExpiresUtc, DateTime seenBeforeUtc, CancellationToken cancellationToken)
    {
        var row = Rows.Single(candidate => candidate.Id == id);
        if (row.RevokedUtc is null && row.LastSeenUtc < seenBeforeUtc)
        {
            row.LastSeenUtc = seenUtc;
            row.IdleExpiresUtc = idleExpiresUtc;
            Touches++;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<OwnerSession>> ListActiveAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<OwnerSession>>(Rows.Where(row => row.IsActiveAt(nowUtc)).OrderByDescending(row => row.LastSeenUtc).ToList());

    public Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken)
    {
        var row = Rows.SingleOrDefault(candidate => candidate.Id == id && candidate.IsActiveAt(revokedUtc));
        if (row is null)
        {
            return Task.FromResult(false);
        }

        row.RevokedUtc = revokedUtc;
        return Task.FromResult(true);
    }

    public Task<bool> RenewAuthenticationAsync(Guid id, DateTime authenticatedUtc, bool byPasskey, CancellationToken cancellationToken)
    {
        var row = Rows.SingleOrDefault(candidate => candidate.Id == id && candidate.IsActiveAt(authenticatedUtc));
        if (row is null)
        {
            return Task.FromResult(false);
        }

        row.AuthenticatedUtc = authenticatedUtc;
        if (byPasskey)
        {
            row.PasskeyVerifiedUtc = authenticatedUtc;
        }

        return Task.FromResult(true);
    }

    public Task<int> RevokeAllAsync(DateTime revokedUtc, CancellationToken cancellationToken)
    {
        var open = Rows.Where(row => row.RevokedUtc is null).ToList();
        open.ForEach(row => row.RevokedUtc = revokedUtc);
        return Task.FromResult(open.Count);
    }

    public Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.RemoveAll(row =>
            row.RevokedUtc < cutoffUtc || row.IdleExpiresUtc < cutoffUtc || row.AbsoluteExpiresUtc < cutoffUtc));
}
