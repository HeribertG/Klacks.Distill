// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The outcome of a passkey step. The string form names the result only, so a log line that prints it never shows the session id.
/// </summary>
/// <param name="Result">How the step ended</param>
/// <param name="RetryAfter">Remaining lock time, only when locked</param>
/// <param name="SessionToken">The session id for the cookie, only after a passkey sign-in</param>
/// <param name="Passkey">The new passkey, only after a registration</param>
/// <param name="Ceremony">The started ceremony, only when the step started one</param>
/// <param name="EffectiveUtc">When an announced change may be done from the restricted session, only when announced</param>
public sealed record PasskeyOutcome(
    PasskeyResult Result,
    TimeSpan? RetryAfter = null,
    string? SessionToken = null,
    PasskeyResource? Passkey = null,
    StartedPasskeyCeremony? Ceremony = null,
    DateTime? EffectiveUtc = null)
{
    public override string ToString() => $"{nameof(PasskeyOutcome)} {Result}";
}
