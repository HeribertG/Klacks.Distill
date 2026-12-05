// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The authenticator set-ups that wait for their confirming code, in memory only (a restart forgets them; the owner starts again). One
/// set-up per key: the key of a signed-in session is its id, the setup of the internet mode has one key of its own. A new set-up under a
/// key replaces the old one. A set-up ends when it is confirmed, when it expires, or after
/// <see cref="Domain.Constants.TotpDefaults.PendingEnrolmentMaxAttempts"/> wrong codes.
/// </summary>
public interface IPendingTotpEnrolmentStore
{
    /// <param name="key">The session id or the setup key</param>
    /// <param name="enrolment">The new set-up</param>
    void Put(string key, PendingTotpEnrolment enrolment);

    /// <param name="key">The session id or the setup key</param>
    /// <param name="nowUtc">The moment of the check; an expired set-up is removed and not returned</param>
    PendingTotpEnrolment? Find(string key, DateTime nowUtc);

    /// <summary>Counts one wrong confirming code; the set-up is removed when it reaches the limit.</summary>
    /// <param name="key">The session id or the setup key</param>
    void CountFailure(string key);

    /// <summary>Removes the set-up, so only one of two parallel confirmations can finish it.</summary>
    /// <param name="key">The session id or the setup key</param>
    /// <param name="enrolment">The set-up the caller checked; another one under the same key is not removed</param>
    /// <returns>False when it was removed or replaced already</returns>
    bool TryRemove(string key, PendingTotpEnrolment enrolment);
}
