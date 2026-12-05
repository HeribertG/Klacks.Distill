// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The state of the second factor for the security page. Never the secret, a code or a hash.
/// </summary>
/// <param name="TotpEnabled">True while a confirmed authenticator is set up</param>
/// <param name="TotpEnrolledUtc">When it was set up; null without one</param>
/// <param name="RecoveryCodesLeft">How many recovery codes are still unused</param>
/// <param name="CanDisable">True when the authenticator may be removed (local mode only)</param>
/// <param name="ReplaceNeedsCurrentCode">True when replacing the authenticator asks for a current code of it (always, except in a session
/// opened with a recovery code)</param>
/// <param name="PasskeyCount">How many passkeys the owner has; the step-up offers a passkey only when there is one</param>
public sealed record SecondFactorStatusResponse(
    bool TotpEnabled, DateTime? TotpEnrolledUtc, int RecoveryCodesLeft, bool CanDisable, bool ReplaceNeedsCurrentCode, int PasskeyCount);