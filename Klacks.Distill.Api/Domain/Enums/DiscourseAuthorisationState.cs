// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The state of a pending Discourse authorisation as the UI polls it. <see cref="Pending"/> and <see cref="RateLimited"/> keep the
/// attempt; every other state ends it.
/// </summary>
public enum DiscourseAuthorisationState
{
    Pending = 0,
    Created = 1,
    Renewed = 2,
    Denied = 3,
    Expired = 4,
    AlreadyExists = 5,
    WrongAccount = 6,
    ScopeNotAllowed = 7,
    RateLimited = 8,
    Failed = 9,
}
