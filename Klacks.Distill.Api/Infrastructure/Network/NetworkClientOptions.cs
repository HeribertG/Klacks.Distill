// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The fixed limits and headers of one named web-source client.
/// </summary>
/// <param name="TimeoutSeconds">Seconds a request, headers and body together, may take</param>
/// <param name="MaxResponseBytes">The most an answer body may hold</param>
/// <param name="MaxJsonDepth">The deepest JSON nesting accepted</param>
/// <param name="UserAgent">The fixed generic user agent</param>
/// <param name="RateLimitRemainingHeader">The header whose value 0 marks the last allowed call, or null</param>
/// <param name="ForbiddenErrorTypeProperty">The JSON property of a 403 body that names the kind of refusal, or null when a 403 body
/// is never read</param>
public sealed record NetworkClientOptions(
    int TimeoutSeconds, long MaxResponseBytes, int MaxJsonDepth, string UserAgent, string? RateLimitRemainingHeader,
    string? ForbiddenErrorTypeProperty = null);
