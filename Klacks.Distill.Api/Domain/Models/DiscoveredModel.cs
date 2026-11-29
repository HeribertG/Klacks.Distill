// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One entry of a provider's model list, as the provider sent it (untrusted text).
/// </summary>
/// <param name="ApiModelId">The provider's id of the model</param>
/// <param name="ModelName">The provider's display name, or null</param>
public sealed record DiscoveredModel(string ApiModelId, string? ModelName);
