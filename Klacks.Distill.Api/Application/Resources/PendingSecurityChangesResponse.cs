// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The state of the recovery way for the security page.
/// </summary>
/// <param name="RecoveryRestricted">Whether the session of the request is restricted to the recovery way</param>
/// <param name="Changes">The open announcements, the soonest first</param>
/// <param name="CancelledAtSignIn">What the sign-in of this session cancelled, until the owner confirms it; empty when nothing</param>
public sealed record PendingSecurityChangesResponse(
    bool RecoveryRestricted,
    IReadOnlyList<PendingSecurityChangeResource> Changes,
    IReadOnlyList<SignInCancelNoticeResource> CancelledAtSignIn);
