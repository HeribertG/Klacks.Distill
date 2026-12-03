// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What the one notification request with a new Misskey token found: the token works and may read notifications, the server refuses
/// the token, the token lacks the permission to read notifications, a rate limit, or no usable answer.
/// </summary>
public enum MisskeyTokenProbeResult
{
    Ok = 0,
    Refused = 1,
    MissingPermission = 2,
    RateLimited = 3,
    Unavailable = 4,
}
