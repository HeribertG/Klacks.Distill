// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer of the setup code check.
/// </summary>
/// <param name="Result">Accepted, refused, or blocked after too many wrong codes</param>
/// <param name="RetryAfter">How long the block still lasts; only for <see cref="SetupCodeCheck.Blocked"/></param>
public readonly record struct SetupCodeVerdict(SetupCodeCheck Result, TimeSpan? RetryAfter);
