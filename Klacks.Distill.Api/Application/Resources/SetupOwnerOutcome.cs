// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Result of the first-start setup.
/// </summary>
/// <param name="Result">Created, or refused because an owner exists or the setup code is wrong or blocked</param>
/// <param name="SecurityStamp">The stamp to put into the session cookie, only when created</param>
/// <param name="RetryAfter">How long the setup code stays blocked; only for <see cref="SetupOwnerResult.SetupCodeBlocked"/></param>
public sealed record SetupOwnerOutcome(SetupOwnerResult Result, string? SecurityStamp, TimeSpan? RetryAfter = null);
