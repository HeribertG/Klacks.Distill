// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The session a request was validated against.
/// </summary>
/// <param name="Id">The row id of the session (device list, sign-out of this device)</param>
/// <param name="AuthenticatedUtc">The last real sign-in of the session, the base of the freshness rule</param>
/// <param name="AuthMethod">How the session was opened; a session opened with a recovery code may replace the authenticator without a
/// code from the old app</param>
/// <param name="PasskeyVerifiedUtc">The last moment a passkey proved the owner in this session (sign-in or step-up); null when none
/// did</param>
/// <param name="RecoveryRestricted">True for a session opened on the recovery way (recovery code, or a passkey still in its wait): its
/// protected changes wait, and changes that could outlast a cancel are refused</param>
public sealed record ValidatedOwnerSession(
    Guid Id, DateTime AuthenticatedUtc, OwnerAuthMethod AuthMethod, DateTime? PasskeyVerifiedUtc = null, bool RecoveryRestricted = false);
