// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Holds started Microsoft sign-ins until they are completed, declined or expired. Bounded: at most
/// <see cref="MicrosoftMailboxDefaults.MaxPendingSignIns"/> sign-ins that have not expired; expired ones are dropped whenever one is
/// added. Thread-safe; lost on restart (the user then starts again).
/// </summary>
public interface IPendingSignInStore
{
    /// <returns>False when the store already holds the maximum of sign-ins that have not expired, reserved places included</returns>
    bool TryAdd(PendingMicrosoftSignIn signIn, DateTime nowUtc);

    /// <summary>
    /// Reserves a place before Microsoft is asked, so that a full store refuses a start without a device code request. A reserved
    /// place counts against the maximum until <see cref="AddReserved"/> fills it or <see cref="ReleaseReservation"/> gives it back.
    /// </summary>
    /// <returns>False when the store already holds the maximum, reserved places included</returns>
    bool TryReserve(DateTime nowUtc);

    /// <summary>
    /// Adds a sign-in into a place reserved with <see cref="TryReserve"/>.
    /// </summary>
    void AddReserved(PendingMicrosoftSignIn signIn);

    /// <summary>
    /// Gives back a place reserved with <see cref="TryReserve"/> that was not filled.
    /// </summary>
    void ReleaseReservation();

    PendingMicrosoftSignIn? Find(Guid signInId);

    /// <summary>
    /// Reserves one poll: true when the next allowed poll time has come (it then moves one interval ahead), false when it is too
    /// early or the sign-in is unknown. Two concurrent callers never both get true for the same interval.
    /// </summary>
    bool TryReservePoll(Guid signInId, DateTime nowUtc);

    /// <summary>
    /// Lengthens the interval and moves the next allowed poll by <see cref="MicrosoftMailboxDefaults.SlowDownStepSeconds"/> (RFC 8628).
    /// </summary>
    void SlowDown(Guid signInId);

    void Remove(Guid signInId);
}
