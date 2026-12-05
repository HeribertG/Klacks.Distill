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

    /// <summary>
    /// Like <see cref="ReserveAsync(IReadOnlyList{AuthThrottleCounter}, DateTime, CancellationToken)"/>, but the attempt is also refused
    /// while one of <paramref name="checkedOnly"/> is locked, without counting on those (the recovery-code way checks its whole-way
    /// counter for every attempt and counts it only after the password proved right).
    /// </summary>
    /// <param name="counters">The counters the attempt counts on</param>
    /// <param name="checkedOnly">Counters that must not be locked, and are not counted</param>
    /// <param name="nowUtc">The moment of the attempt</param>
    Task<AuthThrottleReservation> ReserveAsync(
        IReadOnlyList<AuthThrottleCounter> counters, IReadOnlyList<AuthThrottleCounter> checkedOnly, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Removes the counters of a way after a success on it, the lock level of an escalating counter included.</summary>
    /// <param name="counters">The counters of the way</param>
    Task ClearAsync(IReadOnlyList<AuthThrottleCounter> counters, CancellationToken cancellationToken);

    /// <summary>Removes every counter of every way, every lock and lock level included (the owner lifts the locks after a passkey
    /// step-up).</summary>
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
