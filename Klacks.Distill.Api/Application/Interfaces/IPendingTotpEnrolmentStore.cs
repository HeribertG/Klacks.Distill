// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The authenticator set-ups that wait for their confirming code, in memory only (a restart forgets them; the owner starts again). One
/// set-up per key: the key of a signed-in session is its id, the setup of the internet mode has one key of its own. A new set-up under a
/// key replaces the old one. A set-up ends when it is confirmed, when it expires, or after
/// <see cref="Domain.Constants.TotpDefaults.PendingEnrolmentMaxAttempts"/> attempts.
/// </summary>
public interface IPendingTotpEnrolmentStore
{
    /// <param name="key">The session id or the setup key</param>
    /// <param name="enrolment">The new set-up</param>
    void Put(string key, PendingTotpEnrolment enrolment);

    /// <summary>
    /// Counts one confirming attempt and returns the set-up to check the code against, in one step under one lock, so parallel attempts
    /// never pass <see cref="Domain.Constants.TotpDefaults.PendingEnrolmentMaxAttempts"/>. An expired set-up, or one whose attempts are
    /// used up, is removed and null is returned.
    /// </summary>
    /// <param name="key">The session id or the setup key</param>
    /// <param name="nowUtc">The moment of the attempt</param>
    PendingTotpEnrolment? ReserveAttempt(string key, DateTime nowUtc);

    /// <summary>Removes the set-up, so only one of two parallel confirmations can finish it.</summary>
    /// <param name="key">The session id or the setup key</param>
    /// <param name="enrolment">The set-up the caller checked; another one under the same key is not removed</param>
    /// <returns>False when it was removed or replaced already</returns>
    bool TryRemove(string key, PendingTotpEnrolment enrolment);
}
