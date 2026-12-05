// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The passkey ceremonies that wait for the browser's answer, in memory only (a restart forgets them; the owner tries again). A
/// ceremony is found by the random id the browser holds in the cookie <c>__Host-distill_webauthn</c>; the store keeps only its hash.
/// A ceremony is taken once, whether its answer then passes or not, and an expired one is never returned. Anonymous sign-in ceremonies and
/// ceremonies of a session have separate budgets; a new one beyond its budget drops the oldest of its own kind.
/// </summary>
public interface IPasskeyCeremonyStore
{
    /// <param name="ceremony">The waiting ceremony with its options</param>
    /// <returns>The random id for the cookie</returns>
    string Begin(PendingPasskeyCeremony ceremony);

    /// <summary>
    /// Removes the ceremony (always, so it is used once) and returns it only when it has not expired at <paramref name="nowUtc"/> and
    /// was started for <paramref name="purpose"/> by <paramref name="sessionId"/> (null: the anonymous sign-in).
    /// </summary>
    /// <param name="ceremonyId">The id from the cookie; null when the request carried none</param>
    /// <param name="purpose">What the answer is meant for</param>
    /// <param name="sessionId">The session that sends the answer; null for the sign-in</param>
    /// <param name="nowUtc">The moment of the answer</param>
    PendingPasskeyCeremony? TakeFor(string? ceremonyId, PasskeyCeremonyPurpose purpose, Guid? sessionId, DateTime nowUtc);
}
