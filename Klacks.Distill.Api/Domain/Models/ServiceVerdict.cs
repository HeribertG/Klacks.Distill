// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What the service rule decided for one mail: the service key (set only for Verified and Failed), the authenticity, and whether the
/// mail claims a known service at all (true also for an unverifiable claim, which the pass counts).
/// </summary>
public sealed record ServiceVerdict(string? ServiceKey, ServiceAuthenticity Authenticity, bool ClaimsService)
{
    public static ServiceVerdict None { get; } = new(null, ServiceAuthenticity.None, false);

    public static ServiceVerdict Unverified { get; } = new(null, ServiceAuthenticity.None, true);

    public static ServiceVerdict Verified(string serviceKey) => new(serviceKey, ServiceAuthenticity.Verified, true);

    public static ServiceVerdict Failed(string serviceKey) => new(serviceKey, ServiceAuthenticity.Failed, true);
}
