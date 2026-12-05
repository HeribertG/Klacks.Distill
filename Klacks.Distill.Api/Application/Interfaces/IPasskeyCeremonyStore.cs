// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The passkey ceremonies that wait for the browser's answer, in memory only (a restart forgets them; the owner tries again). A
/// ceremony is found by the random id the browser holds in the cookie <c>__Host-distill_webauthn</c>; the store keeps only its hash.
/// A ceremony is taken once, whether its answer then passes or not, and an expired one is never returned. The store holds at most
/// <see cref="Domain.Constants.PasskeyDefaults.MaxPendingCeremonies"/> ceremonies; a new one beyond that drops the oldest.
/// </summary>
public interface IPasskeyCeremonyStore
{
    /// <param name="ceremony">The waiting ceremony with its options</param>
    /// <returns>The random id for the cookie</returns>
    string Begin(PendingPasskeyCeremony ceremony);

    /// <summary>Removes the ceremony and returns it, when it exists and has not expired at <paramref name="nowUtc"/>.</summary>
    /// <param name="ceremonyId">The id from the cookie; null when the request carried none</param>
    /// <param name="nowUtc">The moment of the answer</param>
    PendingPasskeyCeremony? Take(string? ceremonyId, DateTime nowUtc);
}
