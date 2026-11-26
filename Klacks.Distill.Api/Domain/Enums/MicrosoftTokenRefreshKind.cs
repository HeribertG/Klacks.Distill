// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Outcome of a refresh. <see cref="Rejected"/>: Microsoft no longer accepts the refresh token (revoked, expired, consent withdrawn),
/// a new sign-in is needed. <see cref="Failed"/>: anything else (network, outage, wrong client id); the token may still be good.
/// </summary>
public enum MicrosoftTokenRefreshKind
{
    Refreshed = 0,
    Rejected = 1,
    Failed = 2,
}
