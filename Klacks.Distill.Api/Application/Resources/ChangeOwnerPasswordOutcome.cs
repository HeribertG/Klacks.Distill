// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Result of an owner password change.
/// </summary>
/// <param name="Result">Changed, wrong current password, locked or setup required</param>
/// <param name="SecurityStamp">The new stamp for the renewed cookie, only when changed</param>
/// <param name="RetryAfter">Remaining lock time, only when locked</param>
public sealed record ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult Result, string? SecurityStamp, TimeSpan? RetryAfter);
