// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Outcome of a refresh. <see cref="Rejected"/>: Microsoft no longer accepts the refresh token (revoked, expired, consent withdrawn),
/// a new sign-in is needed. <see cref="Failed"/>: anything else (network, outage); the token may still be good.
/// <see cref="ClientRejected"/>: Microsoft rejected the application id itself (<c>invalid_client</c> or <c>unauthorized_client</c>);
/// the refresh token is untouched and works again once the id is corrected.
/// </summary>
public enum MicrosoftTokenRefreshKind
{
    Refreshed = 0,
    Rejected = 1,
    Failed = 2,
    ClientRejected = 3,
}
