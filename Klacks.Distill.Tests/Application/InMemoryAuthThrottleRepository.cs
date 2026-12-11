// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The brake in memory for handler tests, with the same rules as the database version: refuse without counting while a counter of the
/// way is locked, otherwise count one failure on each counter by <see cref="AuthThrottleRules"/>.
/// </summary>
internal sealed class InMemoryAuthThrottleRepository : IAuthThrottleRepository
{
    private readonly Lock _gate = new();

    internal Dictionary<string, AuthThrottleEntry> Rows { get; } = new(StringComparer.Ordinal);

    /// <summary>Every reservation in order: how many counters it would count on, how many it only checks, and whether it counted.</summary>
    internal List<(int Counted, int CheckedOnly, bool Wrote)> Reservations { get; } = [];

    public Task<AuthThrottleReservation> ReserveAsync(
        IReadOnlyList<AuthThrottleCounter> counters, DateTime nowUtc, CancellationToken cancellationToken) =>
        ReserveAsync(counters, [], nowUtc, cancellationToken);

    public Task<AuthThrottleReservation> ReserveAsync(
        IReadOnlyList<AuthThrottleCounter> counters, IReadOnlyList<AuthThrottleCounter> checkedOnly, DateTime nowUtc, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var longest = counters.Concat(checkedOnly).Select(counter => AuthThrottleRules.RemainingLock(Rows.GetValueOrDefault(counter.Key), nowUtc)).Max();
            Reservations.Add((counters.Count, checkedOnly.Count, longest is null));
            if (longest is not null)
            {
                return Task.FromResult(new AuthThrottleReservation(longest, []));
            }

            var locked = new List<AuthThrottleScope>();
            foreach (var counter in counters)
            {
                if (!Rows.TryGetValue(counter.Key, out var entry))
                {
                    entry = new AuthThrottleEntry { Key = counter.Key, WindowStartUtc = nowUtc };
                    Rows[counter.Key] = entry;
                }

                if (AuthThrottleRules.CountFailure(entry, counter.Policy, nowUtc))
                {
                    locked.Add(counter.Scope);
                }
            }

            return Task.FromResult(new AuthThrottleReservation(null, locked));
        }
    }

    public Task<int> ClearAllAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var count = Rows.Count;
            Rows.Clear();
            return Task.FromResult(count);
        }
    }

    public Task ClearAsync(IReadOnlyList<AuthThrottleCounter> counters, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            foreach (var counter in counters)
            {
                Rows.Remove(counter.Key);
            }
        }

        return Task.CompletedTask;
    }

    public Task<int> DeleteStaleAsync(DateTime nowUtc, DateTime windowStartedBeforeUtc, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
