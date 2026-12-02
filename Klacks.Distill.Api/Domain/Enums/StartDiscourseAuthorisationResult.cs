// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How the start of a Discourse authorisation (new forum or renewal) ended.
/// </summary>
public enum StartDiscourseAuthorisationResult
{
    Started = 0,
    InvalidForum = 1,
    InvalidName = 2,
    NotDiscourse = 3,
    NoDeviceCode = 4,
    ScopeNotAllowed = 5,
    TooManyPending = 6,
    RateLimited = 7,
    ServerUnavailable = 8,
    UnknownAccount = 9,
    NotDiscourseAccount = 10,
}
