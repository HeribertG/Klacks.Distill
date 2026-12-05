// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A new authenticator set-up that waits for its confirming code: the one answer that carries the secret. The string form never prints
/// it.
/// </summary>
/// <param name="Secret">The secret in Base32, to type into the app by hand</param>
/// <param name="OtpAuthUri">The <c>otpauth://</c> address the UI draws as a QR code</param>
/// <param name="ExpiresUtc">When the set-up ends unconfirmed</param>
/// <param name="EnrolmentId">The id the setup of the internet mode must name with the code; null for a signed-in session</param>
public sealed record TotpEnrolmentResponse(string Secret, string OtpAuthUri, DateTime ExpiresUtc, string? EnrolmentId)
{
    public override string ToString() => nameof(TotpEnrolmentResponse);
}