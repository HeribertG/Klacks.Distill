// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Result of an owner sign-in.
/// </summary>
/// <param name="Result">Signed in, wrong password, locked or setup required</param>
/// <param name="SecurityStamp">The stamp to put into the session cookie, only when signed in</param>
/// <param name="RetryAfter">Remaining lock time, only when locked</param>
public sealed record OwnerLoginOutcome(OwnerLoginResult Result, string? SecurityStamp, TimeSpan? RetryAfter);
