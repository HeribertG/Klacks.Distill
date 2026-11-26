// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Response DTO for the Anthropic GET /v1/models endpoint.
/// </summary>
using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Shared;

internal sealed class AnthropicModelsResponse
{
    [JsonPropertyName("data")]
    public List<AnthropicModelEntry> Data { get; set; } = [];
}
