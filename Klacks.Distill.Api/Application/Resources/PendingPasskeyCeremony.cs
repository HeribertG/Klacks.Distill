// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One passkey ceremony that waits for the browser's answer. The options hold the challenge; they are the only copy the answer is
/// checked against.
/// </summary>
/// <param name="Purpose">What the ceremony is for</param>
/// <param name="SessionId">The session that started a step-up or a registration; null for a sign-in</param>
/// <param name="OptionsJson">The options as they were sent to the browser</param>
/// <param name="ExpiresUtc">The end of the ceremony</param>
public sealed record PendingPasskeyCeremony(PasskeyCeremonyPurpose Purpose, Guid? SessionId, string OptionsJson, DateTime ExpiresUtc)
{
    public override string ToString() => $"{nameof(PendingPasskeyCeremony)} {Purpose}";
}
