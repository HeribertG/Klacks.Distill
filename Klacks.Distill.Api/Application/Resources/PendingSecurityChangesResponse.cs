// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The state of the recovery way for the security page.
/// </summary>
/// <param name="RecoveryRestricted">Whether the session of the request is restricted to the recovery way</param>
/// <param name="Changes">The open announcements, the soonest first</param>
public sealed record PendingSecurityChangesResponse(bool RecoveryRestricted, IReadOnlyList<PendingSecurityChangeResource> Changes);
