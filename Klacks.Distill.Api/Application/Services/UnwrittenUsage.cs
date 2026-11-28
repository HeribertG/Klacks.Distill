// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Tokens of model calls made on one day whose usage could not be stored, kept in memory by <see cref="UsageRecordingBreaker"/>.
/// </summary>
/// <param name="Day">The installation's day of the calls</param>
/// <param name="InputTokens">Input tokens not yet stored</param>
/// <param name="OutputTokens">Output tokens not yet stored</param>
public sealed record UnwrittenUsage(DateOnly Day, int InputTokens, int OutputTokens);
