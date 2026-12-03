// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What the probe of a server address found before anything else is asked: a Misskey server that accepts a bearer token, an answer
/// that is not a Misskey server, a Misskey server older than 13.14.0, a rate limit, or no usable answer.
/// </summary>
public enum MisskeyProbeKind
{
    Ok = 0,
    NotMisskey = 1,
    TooOld = 2,
    RateLimited = 3,
    Unavailable = 4,
}
