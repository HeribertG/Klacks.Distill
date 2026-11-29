// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The result of a link start or re-link start.
/// </summary>
/// <param name="Result">What happened</param>
/// <param name="LinkId">The new link's id when started</param>
/// <param name="ExpiresUtc">When the link ends at the latest</param>
/// <param name="HelperReason">Why the helper cannot run, for <see cref="StartLinkResult.HelperUnavailable"/></param>
public sealed record StartLinkOutcome(StartLinkResult Result, Guid? LinkId, DateTime? ExpiresUtc, HelperUnavailableReason? HelperReason)
{
    public static StartLinkOutcome Of(StartLinkResult result) => new(result, null, null, null);
}
