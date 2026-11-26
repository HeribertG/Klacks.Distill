// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Result of the relevance pre-check of one bulk message: a verdict, no usable answer (<see cref="DeservesFullLook"/> is
/// null and <see cref="ProviderUnavailable"/> is false), or a provider that could not be used at all.
/// </summary>
/// <param name="DeservesFullLook">True when the message should go through the full distillation, false when it should stay bulk, null without a usable answer</param>
/// <param name="InputTokens">Input tokens the provider reported for the check</param>
/// <param name="OutputTokens">Output tokens the provider reported for the check</param>
/// <param name="ProviderUnavailable">True when the provider reported a failure or could not be reached</param>
public sealed record BulkCheckOutcome(bool? DeservesFullLook, int InputTokens, int OutputTokens, bool ProviderUnavailable = false);
