// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer of a step of the second factor. The string form names the result only, never a code or the secret.
/// </summary>
/// <param name="Result">How the step ended</param>
/// <param name="RetryAfter">Remaining lock time, only when locked</param>
/// <param name="RecoveryCodes">New recovery codes in clear, only when the step made them (shown once)</param>
/// <param name="Enrolment">A new set-up that waits for its confirming code, only when the step started one</param>
/// <param name="EffectiveUtc">When an announced change may be done from the restricted session, only when announced</param>
/// <param name="Ceremony">The started passkey registration of the setup, only when the passkey step of the setup started one</param>
public sealed record SecondFactorOutcome(
    SecondFactorResult Result,
    TimeSpan? RetryAfter = null,
    IReadOnlyList<string>? RecoveryCodes = null,
    PendingTotpEnrolment? Enrolment = null,
    DateTime? EffectiveUtc = null,
    StartedPasskeyCeremony? Ceremony = null)
{
    public override string ToString() => $"{nameof(SecondFactorOutcome)} {Result}";
}