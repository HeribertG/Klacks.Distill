// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What the probe of a forum address found before anything else is asked: a Discourse forum with the device flow, an answer that is
/// not a Discourse forum, a Discourse forum without the device flow, a rate limit, or no usable answer.
/// </summary>
public enum DiscourseProbeKind
{
    Ok = 0,
    NotDiscourse = 1,
    NoDeviceCode = 2,
    RateLimited = 3,
    Unavailable = 4,
}
