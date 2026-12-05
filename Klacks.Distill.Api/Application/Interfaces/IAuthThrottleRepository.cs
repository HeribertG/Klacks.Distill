// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the persistent sign-in brake (<c>auth_throttle</c>, login design §7.2). An attempt is counted as failed
/// when it is reserved, before the secret is checked, so parallel attempts cannot slip past a limit; a success removes the counters of
/// its way. Reservations and removals run one after the other.
/// </summary>
public interface IAuthThrottleRepository
{
    /// <summary>
    /// Reserves one attempt on every counter of a way, in one transaction: when any of them is locked at <paramref name="nowUtc"/>,
    /// nothing is counted or stored and the answer carries the longest remaining lock; otherwise every counter counts one failure
    /// (<see cref="Domain.Services.AuthThrottleRules.CountFailure"/>) and the answer names the scopes this failure locked.
    /// </summary>
    /// <param name="counters">The counters of the way</param>
    /// <param name="nowUtc">The moment of the attempt</param>
    Task<AuthThrottleReservation> ReserveAsync(IReadOnlyList<AuthThrottleCounter> counters, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Removes the counters of a way after a success on it, the lock level of an escalating counter included.</summary>
    /// <param name="counters">The counters of the way</param>
    Task ClearAsync(IReadOnlyList<AuthThrottleCounter> counters, CancellationToken cancellationToken);

    /// <summary>
    /// Removes every counter, locks and lock levels included: the owner lifts every lock. No route calls it yet; the passkey delivery
    /// (L6) puts it behind a step-up, the reset script does the same in SQL.
    /// </summary>
    /// <returns>The number of rows removed</returns>
    Task<int> ClearAllAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Removes the rows that hold nothing any more: not locked at <paramref name="nowUtc"/>, no lock level, and a window that began
    /// before <paramref name="windowStartedBeforeUtc"/>. A row with a lock level is never removed, so the sweep never resets an
    /// escalation.
    /// </summary>
    /// <returns>The number of rows removed</returns>
    Task<int> DeleteStaleAsync(DateTime nowUtc, DateTime windowStartedBeforeUtc, CancellationToken cancellationToken);
}
