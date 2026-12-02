// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What the identity check of a Discourse user API key found: the owner's identity, a key the forum refuses, a rate limit, or no
/// usable answer.
/// </summary>
public enum DiscourseIdentityCheckKind
{
    Found = 0,
    KeyRefused = 1,
    RateLimited = 2,
    Unavailable = 3,
}
