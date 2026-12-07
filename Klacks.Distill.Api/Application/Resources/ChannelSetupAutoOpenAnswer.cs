// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer of the claim of the guide's one self-opening.
/// </summary>
/// <param name="Claimed">True only for the one request that may open the guide by itself</param>
/// <param name="Overview">The overview to show; null when not claimed</param>
public sealed record ChannelSetupAutoOpenAnswer(bool Claimed, ChannelSetupOverview? Overview);
