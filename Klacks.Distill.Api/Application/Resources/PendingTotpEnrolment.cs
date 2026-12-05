// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// An authenticator set-up that waits for its confirming code; kept in memory only. The string form never prints the secret or the
/// enrolment id.
/// </summary>
/// <param name="Base32Secret">The new secret in Base32, shown once to the owner</param>
/// <param name="ExpiresUtc">After this moment the set-up is gone and must be started again</param>
/// <param name="EnrolmentId">The random id the setup of the internet mode must name with the confirming code; null for a set-up of a
/// signed-in session (that one is bound to the session)</param>
public sealed record PendingTotpEnrolment(string Base32Secret, DateTime ExpiresUtc, string? EnrolmentId)
{
    public override string ToString() => nameof(PendingTotpEnrolment);
}
