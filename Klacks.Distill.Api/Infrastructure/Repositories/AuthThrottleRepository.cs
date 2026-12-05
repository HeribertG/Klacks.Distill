// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the persistent sign-in brake. A reservation runs in one transaction under <see cref="SignInSecurityTables.ThrottleLockSql"/>,
/// so two reservations never read the same count: it reads the rows of the way's counters, refuses without writing anything while one
/// of them is locked (so a flood against a locked way neither counts nor creates rows), and otherwise counts one failure on each by
/// <see cref="AuthThrottleRules"/> and stores the rows. Its rows are detached afterwards, so none stays attached to the scoped
/// context. Removals are single deletes, which wait for a running reservation.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class AuthThrottleRepository(DistillDbContext context) : IAuthThrottleRepository
{
    public Task<AuthThrottleReservation> ReserveAsync(
        IReadOnlyList<AuthThrottleCounter> counters, DateTime nowUtc, CancellationToken cancellationToken) =>
        ReserveAsync(counters, [], nowUtc, cancellationToken);

    public async Task<AuthThrottleReservation> ReserveAsync(
        IReadOnlyList<AuthThrottleCounter> counters, IReadOnlyList<AuthThrottleCounter> checkedOnly, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var keys = counters.Concat(checkedOnly).Select(counter => counter.Key).ToList();
        var touched = new List<AuthThrottleEntry>();
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await context.Database.ExecuteSqlRawAsync(SignInSecurityTables.ThrottleLockSql, cancellationToken);
            var stored = await context.AuthThrottles
                .Where(entry => keys.Contains(entry.Key))
                .ToDictionaryAsync(entry => entry.Key, StringComparer.Ordinal, cancellationToken);
            touched.AddRange(stored.Values);

            var longest = counters
                .Concat(checkedOnly)
                .Select(counter => AuthThrottleRules.RemainingLock(stored.GetValueOrDefault(counter.Key), nowUtc))
                .Max();
            if (longest is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                return new AuthThrottleReservation(longest, []);
            }

            var locked = new List<AuthThrottleScope>();
            foreach (var counter in counters)
            {
                if (!stored.TryGetValue(counter.Key, out var entry))
                {
                    entry = new AuthThrottleEntry { Key = counter.Key, WindowStartUtc = nowUtc };
                    context.AuthThrottles.Add(entry);
                    touched.Add(entry);
                }

                if (AuthThrottleRules.CountFailure(entry, counter.Policy, nowUtc))
                {
                    locked.Add(counter.Scope);
                }
            }

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new AuthThrottleReservation(null, locked);
        }
        finally
        {
            foreach (var entry in touched)
            {
                context.Entry(entry).State = EntityState.Detached;
            }
        }
    }

    public async Task ClearAsync(IReadOnlyList<AuthThrottleCounter> counters, CancellationToken cancellationToken)
    {
        var keys = counters.Select(counter => counter.Key).ToList();
        await context.AuthThrottles.Where(entry => keys.Contains(entry.Key)).ExecuteDeleteAsync(cancellationToken);
    }

    public Task<int> ClearAllAsync(CancellationToken cancellationToken) =>
        context.AuthThrottles.ExecuteDeleteAsync(cancellationToken);

    public Task<int> DeleteStaleAsync(DateTime nowUtc, DateTime windowStartedBeforeUtc, CancellationToken cancellationToken) =>
        context.AuthThrottles
            .Where(entry => entry.LockLevel == 0
                && (entry.LockedUntilUtc == null || entry.LockedUntilUtc <= nowUtc)
                && entry.WindowStartUtc < windowStartedBeforeUtc)
            .ExecuteDeleteAsync(cancellationToken);
}
