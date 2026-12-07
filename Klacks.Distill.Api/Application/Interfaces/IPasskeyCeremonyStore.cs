// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The passkey ceremonies that wait for the browser's answer (a restart forgets them; the owner tries again). The browser holds the id
/// in the cookie <c>__Host-distill_webauthn</c>. An anonymous sign-in ceremony is kept by nobody: its id is the ceremony itself,
/// encrypted and signed, so a flood of starts cannot push out the owner's; its challenge is taken once and given back only when the
/// answer was refused (<see cref="Release"/>). A ceremony of a session is kept in memory under the hash of a random id, has a budget of
/// its own (a new one beyond it drops the oldest) and is taken once, whether its answer then passes or not. The registration of the setup
/// (<see cref="PasskeyCeremonyPurpose.SetupRegistration"/>) has one slot: a new one replaces the waiting one, and it is taken once by the
/// id of the latest start only. An expired ceremony is never returned.
/// </summary>
public interface IPasskeyCeremonyStore
{
    /// <param name="ceremony">The waiting ceremony with its options</param>
    /// <returns>The random id for the cookie</returns>
    string Begin(PendingPasskeyCeremony ceremony);

    /// <summary>
    /// Removes the ceremony (always, so it is used once) and returns it only when it has not expired at <paramref name="nowUtc"/> and
    /// was started for <paramref name="purpose"/> by <paramref name="sessionId"/> (null: the anonymous sign-in or the setup).
    /// </summary>
    /// <param name="ceremonyId">The id from the cookie; null when the request carried none</param>
    /// <param name="purpose">What the answer is meant for</param>
    /// <param name="sessionId">The session that sends the answer; null for the sign-in</param>
    /// <param name="nowUtc">The moment of the answer</param>
    PendingPasskeyCeremony? TakeFor(string? ceremonyId, PasskeyCeremonyPurpose purpose, Guid? sessionId, DateTime nowUtc);

    /// <summary>
    /// Gives the challenge of an anonymous sign-in ceremony back after its answer was refused, so only answers that passed are
    /// remembered against a replay; a ceremony of a session stays used up.
    /// </summary>
    /// <param name="ceremony">The ceremony <see cref="TakeFor"/> returned</param>
    void Release(PendingPasskeyCeremony ceremony);
}
