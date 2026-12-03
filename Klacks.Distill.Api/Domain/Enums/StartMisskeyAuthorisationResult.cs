// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How the start of a Misskey authorisation (new server or renewal) ended.
/// </summary>
public enum StartMisskeyAuthorisationResult
{
    Started = 0,
    InvalidServer = 1,
    InvalidName = 2,
    NotMisskey = 3,
    TooOld = 4,
    TooManyPending = 5,
    RateLimited = 6,
    ServerUnavailable = 7,
    UnknownAccount = 8,
    NotMisskeyAccount = 9,
}
