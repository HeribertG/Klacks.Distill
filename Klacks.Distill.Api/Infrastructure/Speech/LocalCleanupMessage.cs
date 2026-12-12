// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// One chat message of a request to the local cleanup service.
/// </summary>
internal sealed record LocalCleanupMessage(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content)
{
    public override string ToString() => nameof(LocalCleanupMessage);
}
