// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer of the brake to one attempt: refused while a counter of the way is locked, otherwise counted.
/// </summary>
/// <param name="RetryAfter">The longest remaining lock when the attempt is refused (nothing was counted); null when it may go ahead</param>
/// <param name="LockedScopes">The scopes this counted failure locked; they stay locked unless the attempt succeeds</param>
public sealed record AuthThrottleReservation(TimeSpan? RetryAfter, IReadOnlyList<AuthThrottleScope> LockedScopes)
{
    public bool IsRefused => RetryAfter is not null;
}
